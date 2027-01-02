// physics.js:6831-7443 (slice C7.2): the body held together and folding as a body folds. The XPBD distance constraints
// (solveConstraints), the joint limits (solveJointLimits: hinges, cones, the shoulder's range, folds, the head, the spine's twist,
// the limbs kept out of the trunk), correctJoint and stopAtLimits, a limp body's tone, settling and sleep, the limbs' turn about
// their upper bones (resistLimbTwist, holdLimbTwist), and a joint forced past its range: strain, breakJoint and what follows.
// (collideTerrain and lostToSea, :7445-7526, are the ground's: Ground.cs (GroundContact), the boundary moved by those two functions.)
// Particle lists the source writes as array literals (`[P.pelvis, P.neck]`) are fresh arrays here too: a limp body's correctJoint
// keeps them in fighter.atLimits, where the snapshot sees each as its own.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Solver
    {
        // ---- the particles by side (P[`${side}Hip`] ...): "l" or "r" ----
        private static int Shoulder(string side) => side == "l" ? P.LShoulder : P.RShoulder;
        private static int Elbow(string side) => side == "l" ? P.LElbow : P.RElbow;
        private static int Hand(string side) => side == "l" ? P.LHand : P.RHand;
        private static int Hip(string side) => side == "l" ? P.LHip : P.RHip;
        private static int Knee(string side) => side == "l" ? P.LKnee : P.RKnee;
        private static int Foot(string side) => side == "l" ? P.LFoot : P.RFoot;

        /// <summary>
        /// physics.js:6831 solveConstraints(fighter, h, reposition = false): every bone back to its length (XPBD, `compliance` over h²);
        /// `reposition` moves the previous positions with it, so the correction is no speed.
        /// </summary>
        public static void SolveConstraints(Fighter fighter, double h, bool reposition = false)
        {
            double[] x = fighter.X;
            List<Constraint> constraints = fighter.Constraints;
            for (int k = 0; k < constraints.Count; k += 1)
            {
                Constraint bone = constraints[k];
                int i = (int)bone.I;
                int j = (int)bone.J;
                double rest = bone.Rest;
                double compliance = bone.Compliance;
                // (In numbers, not vectors: every constraint, every substep, for every man.)
                double ox = x[i * 3] - x[j * 3];
                double oy = x[i * 3 + 1] - x[j * 3 + 1];
                double oz = x[i * 3 + 2] - x[j * 3 + 2];
                double distance = Js.Or(JsMath.Sqrt(ox * ox + oy * oy + oz * oz), 1e-9);
                double error = distance - rest;
                double weight = fighter.InvMass[i] + fighter.InvMass[j] + compliance / (h * h);
                double lambda = -error / weight;
                double inverse = 1 / distance;
                for (int axis = 0; axis < 3; axis += 1)
                {
                    double normal = (axis == 0 ? ox : axis == 1 ? oy : oz) * inverse;
                    x[i * 3 + axis] += normal * lambda * fighter.InvMass[i];
                    x[j * 3 + axis] -= normal * lambda * fighter.InvMass[j];
                    if (!reposition) continue;
                    fighter.Prev[i * 3 + axis] += normal * lambda * fighter.InvMass[i];
                    fighter.Prev[j * 3 + axis] -= normal * lambda * fighter.InvMass[j];
                }
            }
        }

        /// <summary>
        /// physics.js:6862 correctJoint(fighter, index, others, delta): `index` moved by `delta` (capped per substep: WORLD.limitStep, or
        /// limitStepLimp off his feet) and the particles it hangs from the opposite way, shared by inverse mass. Limp or rising, a
        /// repositioning only, noted in fighter.atLimits for stopAtLimits.
        /// </summary>
        // (The particles it hangs from, `others`, as a count and up to two indices: no array unless one is kept in atLimits. A scratch `delta`
        // and `capped` are the pool's; what is kept in atLimits is the man's own, one for each place in it: Fighter.LimitSlot.)
        private static void CorrectJoint(Tables t, V3Pool v, Fighter fighter, int index, int count, int first, int second, double[] delta)
        {
            double size = V3.Length(delta);
            if (size < 1e-9) return;
            // A limp body has no kick to protect: its limits hold as firmly as ligaments do.
            double step = fighter.State == FighterStates.Up ? t.Config.World.LimitStep : t.Config.World.LimitStepLimp;
            int mark = v.Mark();
            double[] capped = size > step ? v.Scale(delta, step / size) : delta;
            double w0 = fighter.InvMass[index];
            double w1 = count > 0 ? fighter.InvMass[first] / count : 0;
            double w2 = count > 1 ? fighter.InvMass[second] / count : 0;
            double total = 0;
            total = total + w0;
            if (count > 0) total = total + w1;
            if (count > 1) total = total + w2;
            // A limp body's limits only reposition (getting up too: a body unfolding from a heap breaks several limits at once).
            bool reposition = IsLimp(fighter) || fighter.State == FighterStates.Rising;
            // On his feet a limit is a stop too, never a spring: it takes away the speed its parts were closing into it at (as much of it as the
            // step it may move them, the same step as ever) and gives none. So of the step, the previous positions follow all that is not spent
            // stopping: a joint held past its range and not closing is put back at the step's pace with no speed made of it. (Moved in position
            // alone, every substep a joint stayed past its range added the step again to its parts' speed: a thigh a radian past its hip's range
            // with its knee on the ground threw the hips up at 8 m/s.)
            double follow = 1;
            if (!reposition)
            {
                double moved = size > step ? step : size, along = 0;
                double[] x = fighter.X, prev = fighter.Prev;
                for (int axis = 0; axis < 3; axis += 1)
                {
                    double others = count > 0 ? (x[first * 3 + axis] - prev[first * 3 + axis] + (count > 1 ? x[second * 3 + axis] - prev[second * 3 + axis] : 0)) / count : 0;
                    along += (x[index * 3 + axis] - prev[index * 3 + axis] - others) * capped[axis] / moved;
                }
                // (What a unit of the step parts them by: the part's share and its roots' shares, as the roots' middle goes.)
                double parts = (w0 + (count > 0 ? (w1 + w2) / count : 0)) / total;
                follow = along >= 0 ? 1 : 1 - Js.Min(1, -along / (parts * moved));
            }
            for (int pass = 0; pass < 2; pass += 1)
            {
                double[] array = pass == 0 ? fighter.X : fighter.Prev;
                double share = pass == 0 ? 1 : follow;
                if (share <= 0) break;
                for (int axis = 0; axis < 3; axis += 1) array[index * 3 + axis] += capped[axis] * share * (w0 / total);
                if (count > 0) for (int axis = 0; axis < 3; axis += 1) array[first * 3 + axis] -= capped[axis] * share * (w1 / total);
                if (count > 1) for (int axis = 0; axis < 3; axis += 1) array[second * 3 + axis] -= capped[axis] * share * (w2 / total);
            }
            // ...and, repositioned, its motion into the limit is kept: noted here, stopped once the substep's speeds are known.
            if (reposition)
            {
                if (fighter.AtLimits == null) fighter.AtLimits = new List<JointAtLimit>();
                JointAtLimit held = fighter.LimitSlot();
                held.Index = index;
                if (held.Others == null || held.Others.Length != count) held.Others = new double[count];
                if (count > 0) held.Others[0] = first;
                if (count > 1) held.Others[1] = second;
                V3Pool.Copy(v.Scale(capped, 1 / V3.Length(capped)), held.Normal);
                fighter.AtLimits.Add(held);
            }
            v.Release(mark);
        }

        /// <summary>
        /// physics.js:6899 stopAtLimits(fighter): the limits a limp or rising body met this substep stop what is coming to rest against
        /// them: the joint's parts' closing speed into the limit taken away (shared by mass), all of it near rest and less the faster
        /// they close (WORLD.ragdoll.restAgainst). Only takes speed away; empties fighter.atLimits (the same list).
        /// </summary>
        public static void StopAtLimits(Tables t, Fighter fighter)
        {
            List<JointAtLimit> engaged = fighter.AtLimits;
            if (engaged == null || engaged.Count == 0) return;
            for (int at = 0; at < engaged.Count; at += 1)
            {
                JointAtLimit held = engaged[at];
                int index = (int)held.Index;
                double[] others = held.Others;
                double[] normal = held.Normal;
                double othersMass = 0;
                double othersAlong = 0;
                for (int order = 0; order < others.Length; order += 1)
                {
                    int other = (int)others[order];
                    double kg = 1 / fighter.InvMass[other];
                    othersMass += kg;
                    othersAlong += Along(fighter, other, normal) * kg;
                }
                double closing = Along(fighter, index, normal) - (othersMass > 0 ? othersAlong / othersMass : 0);
                double resting = t.Config.World.Ragdoll.RestAgainst;
                if (closing >= 0 || -closing > resting) continue;
                // Equal and opposite impulses that bring the closing speed to nothing.
                double reduced = 1 / (fighter.InvMass[index] + (othersMass > 0 ? 1 / othersMass : 0));
                double impulse = -closing * reduced * (1 + closing / resting);
                for (int axis = 0; axis < 3; axis += 1)
                {
                    fighter.V[index * 3 + axis] += normal[axis] * impulse * fighter.InvMass[index];
                    for (int order = 0; order < others.Length; order += 1) fighter.V[(int)others[order] * 3 + axis] -= (normal[axis] * impulse) / othersMass;
                }
            }
            engaged.Clear();
        }

        // stopAtLimits' `along(particle)`: the particle's speed along the limit's normal.
        private static double Along(Fighter fighter, int particle, double[] normal) =>
            fighter.V[particle * 3] * normal[0] + fighter.V[particle * 3 + 1] * normal[1] + fighter.V[particle * 3 + 2] * normal[2];

        /// <summary>
        /// physics.js:6931 solveJointLimits(world, fighter, h): hinges and cones, so a body folds the way a body folds; a joint forced
        /// well past its range breaks (strain). `h` is this fighter's own step (fighter.limitStep, read by strain).
        /// </summary>
        public static void SolveJointLimits(World world, Fighter fighter, double h)
        {
            Tables t = world.Tables;
            CfgWorld W = t.Config.World;
            // Strain leaks away every step, whether or not the joint is still over its range.
            fighter.LimitStep = h;
            if (fighter.Strain != null)
            {
                // (`for (const joint in fighter.strain)`: the keys taken as the loop starts, the values read live.)
                List<string> joints = world.Engine.Physics.StrainJoints;
                fighter.Strain.KeysInto(joints);
                for (int at = 0; at < joints.Count; at += 1) fighter.Strain[joints[at]] *= JsMath.Exp(-W.Joint.StrainLeak * h);
            }
            bool limp = IsLimp(fighter);
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            double[] pelvis = v.Point(fighter.X, P.Pelvis);
            double[] neck = v.Point(fighter.X, P.Neck);
            double[] trunkUp = v.Normalize(v.Sub(neck, pelvis));
            double[] across = v.Sub(v.Point(fighter.X, P.LHip), v.Point(fighter.X, P.RHip));
            double[] leftward = v.Normalize(v.Sub(v.Point(fighter.X, P.LShoulder), v.Point(fighter.X, P.RShoulder)));
            // Local axes are x forward, y up, z left, so forward = up x left. Hips edge-on to the trunk have no forward to bend towards.
            double[] forwardRaw = v.Cross(trunkUp, across);
            bool hingeDefined = V3.Length(forwardRaw) > 0.3 * V3.Length(across);
            double[] forward = v.Normalize(forwardRaw);
            Lengths L = fighter.Body.Lengths;
            // Running, a knee bends forward along his way, not the pelvis's front.
            double[] kneeForward = fighter.RunPose > 0 ? v.Normalize(v.Lerp(forward, RunForward(v, fighter, trunkUp), fighter.RunPose.Value)) : forward;
            // The shoulders' own frame: the upper arm's range is measured in it (a limp man's as a standing one's: the joint is the same joint).
            TrunkAxes shoulderAxes = Joints.TrunkAxesInto(v.AxesA, pelvis, neck, v.Point(fighter.X, P.LShoulder), v.Point(fighter.X, P.RShoulder));
            // The hips' left, square to the trunk: the thigh's range is measured from it.
            double[] hipLeft = hingeDefined ? v.Normalize(v.Sub(across, v.Scale(trunkUp, V3.Dot(across, trunkUp)))) : null;
            CfgWorldJointShoulder shoulderRange = Joints.ShoulderRangeOf(t, fighter.Body);

            for (int at = 0; at < 2; at += 1)
            {
                int inner = v.Mark();
                string side = at == 0 ? "l" : "r";
                double sign = side == "l" ? 1 : -1;
                // Knees bend only forward.
                if (hingeDefined) Hinge(world, fighter, side == "l" ? "lKnee" : "rKnee", Hip(side), Knee(side), Foot(side), kneeForward, L.Shank);
                // Elbows bend only towards their natural side; an arm on a weapon bends down and out, never back.
                bool weaponArm = fighter.Intent.WeaponArms != null && fighter.Intent.WeaponArms.Contains(side);
                double[] elbowSide = v.Normalize(v.Add(v.Add(v.Scale(forward, weaponArm ? 0.15 : -0.4), v.Scale(trunkUp, -1)), v.Scale(leftward, 0.5 * sign)));
                if (hingeDefined) Hinge(world, fighter, side == "l" ? "lElbow" : "rElbow", Shoulder(side), Elbow(side), Hand(side), elbowSide, L.ForearmToFist);
                // Hips: the thigh swings as far as a hip lets it each way (Body/Anatomy.cs), whatever state he is in.
                HipLimit(world, fighter, side == "l" ? "lHip" : "rHip", Hip(side), Knee(side), trunkUp, forward, hipLeft, sign);
                // Shoulders: the upper arm no further behind the trunk nor across it than a shoulder goes.
                if (shoulderAxes != null) HoldShoulder(t, v, fighter, side, shoulderAxes, shoulderRange);
                // A limb folds until its own flesh meets: the same angle for every body, the distance its bones' lengths make of it.
                FoldLimit(t, v, fighter, Hip(side), Foot(side), Anatomy.FoldedReach(L.Thigh, L.Shank, Anatomy.KneeFold));
                FoldLimit(t, v, fighter, Shoulder(side), Hand(side), Anatomy.FoldedReach(L.UpperArm, L.ForearmToFist, Anatomy.ElbowFold));
                v.Release(inner);
            }
            if (fighter.Body.Gear.HeadLocked) LockHead(t, v, fighter, trunkUp, leftward);
            // (The neck and the spine turn as far limp as alive: the ranges are the joints', not the muscles'. The neck's is by the way it leans
            // (Body/Anatomy.cs); WORLD.headCone and WORLD.ragdoll's own headCone, spineTwist and hingeSlack are no longer read.)
            else
            {
                double[] headWay = v.Sub(v.Point(fighter.X, P.Head), neck);
                ConeLimit(world, fighter, "neck", P.Neck, P.Head, trunkUp, Anatomy.NeckReach(V3.Dot(headWay, v.Cross(trunkUp, leftward)), V3.Dot(headWay, leftward)));
            }
            TwistLimit(t, v, fighter, trunkUp, W.SpineTwist);
            // Getting up, a body still unfolding keeps its limbs out of its trunk as a limp one does.
            if (limp) HoldLimbTwist(world, fighter);
            // A limp body's limits reposition its parts; the bones they stretched are set back the same way. Its limbs are then kept
            // out of its trunk, last, so nothing pulls them back in.
            if (limp) SolveConstraints(fighter, h, true);
            v.Release(mark);
            // His limbs' bones out of his own trunk: last, so nothing pulls them back in.
            KeepLimbsOutOfTrunk(fighter, world);
        }

        /// <summary>
        /// physics.js:6997 holdShoulder(fighter, side, axes, range): an upper arm pointing further behind the trunk than the joint goes
        /// is turned forward about the shoulder to the edge of its range, the forearm carried with it (correctJoint's caps); and one pointing
        /// further across the midline than a shoulder reaches (Body/Anatomy.cs) is turned back out the same way.
        /// </summary>
        private static void HoldShoulder(Tables t, V3Pool v, Fighter fighter, string side, TrunkAxes axes, CfgWorldJointShoulder range)
        {
            int mark = v.Mark();
            double[] shoulder = v.Point(fighter.X, Shoulder(side));
            double[] upper = v.Sub(v.Point(fighter.X, Elbow(side)), shoulder);
            double length = V3.Length(upper);
            if (length < 1e-6) { v.Release(mark); return; }
            double along = V3.Dot(upper, axes.Forward) / length;
            double elevation = JsMath.Asin(Js.Max(-1, Js.Min(1, V3.Dot(upper, axes.Up) / length)));
            double limit = Joints.ShoulderBehindLimit(range, elevation);
            if (JsMath.Asin(Js.Max(-1, Js.Min(1, -along))) > limit)
            {
                // The same way out from the trunk (up and across kept in proportion), brought forward to the limit.
                double[] rest = v.Sub(upper, v.Scale(axes.Forward, along * length));
                if (V3.Length(rest) >= 1e-6) TurnUpperArm(t, v, fighter, side, upper, v.Scale(v.Add(v.Scale(axes.Forward, -JsMath.Sin(limit)), v.Scale(v.Normalize(rest), JsMath.Cos(limit))), length), length);
                v.Release(mark);
                return;
            }
            // Across the midline: towards the other shoulder (his right for the left arm).
            double inward = side == "l" ? -1 : 1;
            double over = inward * V3.Dot(upper, axes.Left) / length;
            if (over <= Anatomy.SinLeastAcross) { v.Release(mark); return; }
            double reach = Anatomy.ShoulderAcrossLimit(elevation);
            if (JsMath.Asin(Js.Max(-1, Js.Min(1, over))) > reach)
            {
                double[] rest = v.Sub(upper, v.Scale(axes.Left, V3.Dot(upper, axes.Left)));
                if (V3.Length(rest) >= 1e-6) TurnUpperArm(t, v, fighter, side, upper, v.Scale(v.Add(v.Scale(axes.Left, inward * JsMath.Sin(reach)), v.Scale(v.Normalize(rest), JsMath.Cos(reach))), length), length);
            }
            v.Release(mark);
        }

        // holdShoulder's turn: the upper arm taken to `limited` about the shoulder, the forearm given the same turn.
        private static void TurnUpperArm(Tables t, V3Pool v, Fighter fighter, string side, double[] upper, double[] limited, double length)
        {
            double[] axis = v.Cross(upper, limited);
            double sin = V3.Length(axis) / (length * length);
            if (sin < 1e-6) return;
            double angle = JsMath.Atan2(sin, V3.Dot(upper, limited) / (length * length));
            double[] unit = v.Normalize(axis);
            int hand = Hand(side);
            double[] lower = v.Sub(v.Point(fighter.X, hand), v.Point(fighter.X, Elbow(side)));
            CorrectJoint(t, v, fighter, Elbow(side), 1, Shoulder(side), 0, v.Sub(limited, upper));
            double[] elbow = v.Point(fighter.X, Elbow(side));
            CorrectJoint(t, v, fighter, hand, 0, 0, 0, v.Sub(v.Add(elbow, v.TurnAbout(lower, unit, angle)), v.Point(fighter.X, hand)));
        }

        /// <summary>
        /// The thigh within the hip's range (Body/Anatomy.cs HipReach: further forward than back, further out than across the other leg), by
        /// coneLimit's turn about the hip towards straight down the trunk. Hips edge-on to the trunk have no forward: the forward reach all round.
        /// </summary>
        private static void HipLimit(World world, Fighter fighter, string joint, int hip, int knee, double[] trunkUp, double[] forward, double[] hipLeft, double sign)
        {
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            double[] down = v.Scale(trunkUp, -1);
            double reach = Anatomy.HipFlex;
            if (hipLeft != null)
            {
                double[] thigh = v.Sub(v.Point(fighter.X, knee), v.Point(fighter.X, hip));
                reach = Anatomy.HipReach(V3.Dot(thigh, forward), sign * V3.Dot(thigh, hipLeft));
            }
            // (No strain is counted from this range: it is narrower one way than another, and the cone it replaces broke only past any angle a
            // thigh reaches. A hip breaks by a blow, a tread or a fall: Wounds and Ground.)
            ConeLimit(world, fighter, null, hip, knee, down, reach);
            v.Release(mark);
        }

        /// <summary>
        /// His limbs' bones kept out of his own trunk (it replaces physics.js:7027 keepArmsOffRibs and :7117 keepOutOfTrunk, which pushed elbows, hands,
        /// knees and feet as points out of a round tube: a forearm from an elbow behind the back to a hand before the chest went through the ribs). Each
        /// bone is a capsule of its segment's radius, the trunk a tube of its drawn section (Body/BodyVolume.cs): where a bone lies in it, bone and trunk
        /// are moved apart along the section's way out, shared by their masses (the bone's two ends by where on it the place is; an upper bone's root is
        /// the trunk's own), and what speed they were closing at is taken away, shared the same way. The way out is the one at the place the bone was
        /// nearest before this substep moved it, so a bone that comes at the trunk fast is put back on the side it came from, not out of the far one.
        /// A contact, not a spring: it moves the previous positions with the present ones and only ever takes speed away. The same for a man standing,
        /// striking, mounted, falling, limp or dead: flesh does not change with his state.
        /// </summary>
        public static void KeepLimbsOutOfTrunk(Fighter fighter, World world = null)
        {
            BodyVolume volume = BodyVolume.Of(fighter.Body);
            if (volume == null) return;
            double[] x = fighter.X;
            if (!SpineFrame.From(x, out SpineFrame frame)) return;
            double[] prev = fighter.Prev;
            double[] mass = fighter.InvMass;
            bool before = false, beforeMade = false;
            SpineFrame was = default;
            // (a leg's bones reach the trunk only with a knee or a foot up past the hips)
            bool legs = Above(x, frame, P.LKnee) || Above(x, frame, P.RKnee) || Above(x, frame, P.LFoot) || Above(x, frame, P.RFoot);
            // (a part of a man cut through the trunk has only its own limbs: the other part's are phantoms on its skeleton)
            HalfPart part = fighter.Part;
            int first = part != null && !part.Upper ? 4 : 0, last = part != null && part.Upper ? 4 : legs ? 8 : 4;
            for (int bone = first; bone < last; bone += 1)
            {
                bool arm = bone < 4, upper = (bone & 2) == 0, left = (bone & 1) == 0;
                int a = arm ? (upper ? (left ? P.LShoulder : P.RShoulder) : (left ? P.LElbow : P.RElbow)) : (upper ? (left ? P.LHip : P.RHip) : (left ? P.LKnee : P.RKnee));
                int b = arm ? (upper ? (left ? P.LElbow : P.RElbow) : (left ? P.LHand : P.RHand)) : (upper ? (left ? P.LKnee : P.RKnee) : (left ? P.LFoot : P.RFoot));
                double r = arm ? (upper ? volume.UpperArm : volume.Forearm) : (upper ? volume.Thigh : volume.Shank);
                double from = upper ? (arm ? BodyVolume.UpperArmFrom : BodyVolume.ThighFrom) : 0;
                int a3 = a * 3, b3 = b * 3;
                if (!volume.Deepest(frame, arm, r, x[a3], x[a3 + 1], x[a3 + 2], x[b3], x[b3 + 1], x[b3 + 2], from, out TrunkContact c)) continue;
                // Which way is out: where the bone was nearest the trunk's edge before it moved, if it was nearer the edge then.
                c.Normal(out double across, out double fore);
                if (!beforeMade) { before = SpineFrame.From(prev, out was); beforeMade = true; }
                if (before)
                {
                    volume.Deepest(was, arm, r, prev[a3], prev[a3 + 1], prev[a3 + 2], prev[b3], prev[b3 + 1], prev[b3 + 2], from, out TrunkContact earlier, true);
                    if (earlier.Rho > c.Rho && !double.IsInfinity(earlier.Rho)) earlier.Normal(out across, out fore);
                }
                double depth = c.Exit(across, fore);
                if (depth < 1e-7) continue;
                frame.Outward(c.U, across, fore, out double nx, out double ny, out double nz);
                // The place's share of each particle: the bone's ends by where it is on the bone (an upper bone's root is the trunk's own), the
                // trunk's by how far up the spine.
                double wn = c.U < 0 ? 0 : c.U > 1 ? 1 : c.U;
                MoveApart(world, fighter, a, b, c.S, upper, P.Pelvis, 1 - wn, P.Neck, wn, nx, ny, nz, depth);
            }
            // His forearms out of his own head (a ball): the hand at his cheek lies against it. And out of what he wears on it (Body/HeadPiece.cs: the
            // helmet's own size), looked at only where the bone is within its furthest reach.
            if (first == 0)
            {
                HeadPiece piece = volume.Piece;
                HeadFrame head = default;
                bool headMade = false, headIs = false;
                for (int side = 0; side < 2; side += 1)
                {
                    int a3 = (side == 0 ? P.LElbow : P.RElbow) * 3, b3 = (side == 0 ? P.LHand : P.RHand) * 3;
                    const int h3 = P.Head * 3;
                    double fx = x[b3] - x[a3], fy = x[b3 + 1] - x[a3 + 1], fz = x[b3 + 2] - x[a3 + 2], size = fx * fx + fy * fy + fz * fz;
                    double s = size < 1e-12 ? 0 : ((x[h3] - x[a3]) * fx + (x[h3 + 1] - x[a3 + 1]) * fy + (x[h3 + 2] - x[a3 + 2]) * fz) / size;
                    if (s < 0) s = 0; else if (s > 1) s = 1;
                    double nx = x[a3] + fx * s - x[h3], ny = x[a3 + 1] + fy * s - x[h3 + 1], nz = x[a3 + 2] + fz * s - x[h3 + 2];
                    double reach = volume.Head + volume.Forearm, apart = nx * nx + ny * ny + nz * nz;
                    if (piece != null)
                    {
                        piece.Looks += 1;
                        double far = piece.Reach + volume.Forearm;
                        if (apart < far * far)
                        {
                            if (!headMade) { headIs = HeadFrame.From(x, out head); headMade = true; }
                            if (headIs && piece.Deepest(head, x[a3], x[a3 + 1], x[a3 + 2], x[b3], x[b3 + 1], x[b3 + 2], volume.Forearm, out double ps, out double px, out double py, out double pz, out double deep)
                                && (apart >= reach * reach || apart < 1e-12 || deep > reach - JsMath.Sqrt(apart)))
                            {
                                MoveApart(world, fighter, a3 / 3, b3 / 3, ps, false, P.Head, 1, P.Head, 0, px, py, pz, deep);
                                continue;
                            }
                        }
                    }
                    if (apart >= reach * reach || apart < 1e-12) continue;
                    apart = JsMath.Sqrt(apart);
                    MoveApart(world, fighter, a3 / 3, b3 / 3, s, false, P.Head, 1, P.Head, 0, nx / apart, ny / apart, nz / apart, reach - apart);
                }
            }
        }

        // keepLimbsOutOfTrunk: a place on a bone (`s` of the way from particle a to b; `rooted`: a is the trunk's own and is not pushed) and a place on
        // the body (shared by particles c and d) moved apart by `depth` along the unit (nx, ny, nz), shared by their masses, and the speed they were
        // closing at taken away, shared the same way: the previous positions move with the present ones, less what stops the closing. A part lying on
        // the floor is not pushed down into it (the floor would only put it back, and the body over it would sink through it a little each substep):
        // what lies on it is lifted instead, and comes to rest on it.
        private static void MoveApart(World world, Fighter fighter, int a, int b, double s, bool rooted, int c, double wc, int d, double wd, double nx, double ny, double nz, double depth)
        {
            double[] x = fighter.X, prev = fighter.Prev, mass = fighter.InvMass;
            int a3 = a * 3, b3 = b * 3, c3 = c * 3, d3 = d * 3;
            double ma = rooted ? 0 : (1 - s) * mass[a], mb = s * mass[b], mc = wc * mass[c], md = wd * mass[d];
            if (world != null && ny < -0.2)
            {
                if (ma > 0 && OnFloor(world, fighter, a)) ma = 0;
                if (mb > 0 && OnFloor(world, fighter, b)) mb = 0;
            }
            else if (world != null && ny > 0.2)
            {
                if (mc > 0 && OnFloor(world, fighter, c)) mc = 0;
                if (md > 0 && OnFloor(world, fighter, d)) md = 0;
            }
            double total = (1 - s) * ma + s * mb + wc * mc + wd * md;
            if (total < 1e-12) return;
            double closing = 0;
            for (int axis = 0; axis < 3; axis += 1)
            {
                double normal = axis == 0 ? nx : axis == 1 ? ny : nz;
                double limb = (1 - s) * (x[a3 + axis] - prev[a3 + axis]) + s * (x[b3 + axis] - prev[b3 + axis]);
                double body = wc * (x[c3 + axis] - prev[c3 + axis]) + wd * (x[d3 + axis] - prev[d3 + axis]);
                closing += (limb - body) * normal;
            }
            double apart = depth / total;
            double stop = closing < 0 ? -closing / total : 0;
            // What of it his own muscles press the arm on his trunk with, his shoulder draws back by as much: between the two his trunk is not moved, only the arm stopped. (Without
            // that a hand asked for through his own body, a hilt's lower hand across his belly, drove the whole man along by a push that came from nowhere, and over on his back.)
            double given = Js.Max(0, stop - (a < P.Pelvis ? OwnPress(fighter, a3, b3, s, rooted, nx, ny, nz) : 0));
            for (int axis = 0; axis < 3; axis += 1)
            {
                double normal = axis == 0 ? nx : axis == 1 ? ny : nz;
                double move = normal * apart, slow = normal * (apart - stop), back = normal * (apart - given);
                x[a3 + axis] += move * ma; prev[a3 + axis] += slow * ma;
                x[b3 + axis] += move * mb; prev[b3 + axis] += slow * mb;
                x[c3 + axis] -= move * mc; prev[c3 + axis] -= back * mc;
                x[d3 + axis] -= move * md; prev[d3 + axis] -= back * md;
            }
        }

        // moveApart: how hard (kg m/s, this substep) his own muscles press an arm's bone in against the way out (nx, ny, nz), at a place `s` along it.
        private static double OwnPress(Fighter fighter, int a3, int b3, double s, bool rooted, double nx, double ny, double nz)
        {
            double[] push = fighter.ArmPush;
            double press = -s * (push[b3] * nx + push[b3 + 1] * ny + push[b3 + 2] * nz);
            if (!rooted) press -= (1 - s) * (push[a3] * nx + push[a3 + 1] * ny + push[a3 + 2] * nz);
            return Js.Max(0, press);
        }

        // moveApart: the part's ball is on the floor under it (within 3 mm).
        private static bool OnFloor(World world, Fighter fighter, int index)
        {
            int at = index * 3;
            double[] x = fighter.X;
            return x[at + 1] - fighter.Radius[index] <= GroundContact.FloorUnder(world.Tables.Config, world.Arena, x[at + 2], x[at], x[at + 1], world.Memo) + 0.003;
        }

        // keepLimbsOutOfTrunk: a particle further up the trunk's line than a leg's bones are held out from.
        private static bool Above(double[] x, in SpineFrame f, int index) =>
            (x[index * 3] - f.Px) * f.Ux + (x[index * 3 + 1] - f.Py) * f.Uy + (x[index * 3 + 2] - f.Pz) * f.Uz > BodyVolume.LegFrom * f.Length;

        /// <summary>physics.js:7046 isLimp(fighter): down or out, the muscles have let go.</summary>
        public static bool IsLimp(Fighter fighter) => fighter.State == FighterStates.Down || fighter.State == FighterStates.Out;

        /// <summary>physics.js:7055 relaxedTone(fighter, h): each bone's two ends damped towards moving together, their shared momentum kept.</summary>
        public static void RelaxedTone(Tables t, Fighter fighter, double h)
        {
            double share = 1 - JsMath.Exp(-t.Config.World.Ragdoll.ToneDamping * h);
            List<Constraint> constraints = fighter.Constraints;
            for (int k = 0; k < constraints.Count; k += 1)
            {
                int i = (int)constraints[k].I;
                int j = (int)constraints[k].J;
                double total = fighter.InvMass[i] + fighter.InvMass[j];
                for (int axis = 0; axis < 3; axis += 1)
                {
                    double relative = fighter.V[i * 3 + axis] - fighter.V[j * 3 + axis];
                    double change = relative * share;
                    fighter.V[i * 3 + axis] -= change * (fighter.InvMass[i] / total);
                    fighter.V[j * 3 + axis] += change * (fighter.InvMass[j] / total);
                }
            }
        }

        /// <summary>physics.js:7069 settleWhenStill(fighter, h): how long a limp body has lain slower than WORLD.ragdoll.sleepSpeed; 0 for a live one.</summary>
        public static void SettleWhenStill(Tables t, Fighter fighter, double h)
        {
            if (!IsLimp(fighter))
            {
                fighter.StillFor = 0;
                return;
            }
            double fastest = 0;
            for (int index = 0; index < P.Count; index += 1) fastest = Js.Max(fastest, JsMath.Hypot(fighter.V[index * 3], fighter.V[index * 3 + 1], fighter.V[index * 3 + 2]));
            // (Awake since he was woken out of being gone: Asleep's clock.)
            if (fighter.RousedFor >= 0) fighter.RousedFor += h;
            fighter.StillFor = fastest < t.Config.World.Ragdoll.SleepSpeed ? Js.Coalesce(fighter.StillFor, 0) + h : 0;
        }

        /// <summary>physics.js:7080 asleep(fighter): gone, or limp and lying still long enough to stop simulating it.</summary>
        /// <summary>
        /// (A gone man woken because what he lay on moved, Rouse, is asleep again once he lies still, as any limp man; or gone again by the same
        /// clock as at first, WORLD.goneSeconds awake since he was woken: a limp body does not always come to rest, a foot may go on shaking in the mud.)
        /// </summary>
        public static bool Asleep(Tables t, Fighter fighter) =>
            fighter.Dormant == true || (Gone(t, fighter) && !(fighter.RousedFor <= t.Config.World.GoneSeconds)) || (IsLimp(fighter) && Js.Coalesce(fighter.StillFor, 0) > t.Config.World.Ragdoll.SleepSeconds);

        /// <summary>
        /// A sleeper woken, to move whole again (bones, joints, floor): what he lay on is no longer held still under him. He must lie still anew
        /// to sleep, gone or not, and notes anew what he lies on.
        /// </summary>
        public static void Rouse(Fighter fighter)
        {
            fighter.StillFor = 0;
            fighter.RousedFor = 0;
            fighter.RestsOnA = null;
            fighter.RestsOnB = null;
        }

        /// <summary>Noted: he lies on <paramref name="other"/>'s body (Contacts.PushApart, as it finds them so).</summary>
        public static void NoteRest(Fighter fighter, Fighter other) => fighter.RestOn(other);

        /// <summary>Whether <paramref name="other"/> is a body he was noted lying on in his last step awake.</summary>
        public static bool RestsOn(Fighter fighter, Fighter other) => other != null && (ReferenceEquals(fighter.RestsOnA, other) || ReferenceEquals(fighter.RestsOnB, other));

        /// <summary>A body he lay on that is not held still any more (awake: getting up, shoved, itself woken).</summary>
        public static bool SupportAwake(Tables t, Fighter fighter) =>
            (fighter.RestsOnA != null && !Asleep(t, fighter.RestsOnA)) || (fighter.RestsOnB != null && !Asleep(t, fighter.RestsOnB));

        /// <summary>physics.js:7085 gone(fighter): dormant, or out longer than WORLD.goneSeconds.</summary>
        public static bool Gone(Tables t, Fighter fighter) => fighter.Dormant == true || (fighter.State == FighterStates.Out && Js.Coalesce(fighter.OutFor, 0) > t.Config.World.GoneSeconds);

        /// <summary>physics.js:7090 twistLimit(fighter, trunkUp, limit): hips and shoulders turn against each other about the trunk by at most `limit`.</summary>
        private static void TwistLimit(Tables t, V3Pool v, Fighter fighter, double[] trunkUp, double limit)
        {
            int mark = v.Mark();
            double[] hips = Flat(v, fighter, trunkUp, P.LHip, P.RHip);
            double[] shoulders = Flat(v, fighter, trunkUp, P.LShoulder, P.RShoulder);
            if (V3.Length(hips) < 1e-6 || V3.Length(shoulders) < 1e-6) { v.Release(mark); return; }
            double angle = JsMath.Atan2(V3.Dot(v.Cross(v.Normalize(hips), v.Normalize(shoulders)), trunkUp), V3.Dot(v.Normalize(hips), v.Normalize(shoulders)));
            double excess = System.Math.Abs(angle) - limit;
            if (excess <= 0) { v.Release(mark); return; }
            // Turn each end half the excess towards the other, about its own centre.
            double sign = Js.Sign(angle);
            TurnEnds(t, v, fighter, trunkUp, P.LHip, P.RHip, P.Pelvis, (sign * excess) / 2);
            TurnEnds(t, v, fighter, trunkUp, P.LShoulder, P.RShoulder, P.Neck, (-sign * excess) / 2);
            v.Release(mark);
        }

        // twistLimit's `flat(left, right)`: the line across, flattened onto the plane square to the trunk.
        private static double[] Flat(V3Pool v, Fighter fighter, double[] trunkUp, int left, int right)
        {
            double[] across = v.Sub(v.Point(fighter.X, left), v.Point(fighter.X, right));
            return v.Sub(across, v.Scale(trunkUp, V3.Dot(across, trunkUp)));
        }

        // twistLimit's `turn(left, right, centre, amount)`: each end turned about the trunk's axis through its centre.
        private static void TurnEnds(Tables t, V3Pool v, Fighter fighter, double[] trunkUp, int left, int right, int centre, double amount)
        {
            for (int at = 0; at < 2; at += 1)
            {
                int index = at == 0 ? left : right;
                int inner = v.Mark();
                double[] offset = v.Sub(v.Point(fighter.X, index), v.Point(fighter.X, centre));
                double[] radial = v.Sub(offset, v.Scale(trunkUp, V3.Dot(offset, trunkUp)));
                // Turned, not pushed along the tangent: a push lengthens the hips and shoulders, and the bones' pull back is speed.
                CorrectJoint(t, v, fighter, index, 1, centre, 0, v.Sub(v.TurnAbout(radial, trunkUp, amount), radial));
                v.Release(inner);
            }
        }

        /// <summary>physics.js:7136 runForward(fighter, trunkUp): his way (the facing), square to his trunk: the front of a runner's knees.</summary>
        private static double[] RunForward(V3Pool v, Fighter fighter, double[] trunkUp)
        {
            double[] ahead = v.YawRotate(1, 0, 0, fighter.Yaw);
            return v.Normalize(v.Sub(ahead, v.Scale(trunkUp, V3.Dot(ahead, trunkUp))));
        }

        /// <summary>
        /// physics.js:7145 hinge(world, fighter, joint, root, middle, end, bendSide, lever): the middle joint may not cross the root-end line
        /// to the wrong side (past WORLD.joint.straightAllowance, whatever state he is in).
        /// </summary>
        private static void Hinge(World world, Fighter fighter, string joint, int root, int middle, int end, double[] bendSide, double lever)
        {
            if (fighter.Broken.Contains(joint)) return;
            CfgWorld W = world.Tables.Config.World;
            // (In numbers, not small arrays: vec's arithmetic in its order, the same bend bit for bit.)
            double[] x = fighter.X;
            int ar = root * 3;
            int br = middle * 3;
            int cr = end * 3;
            double dx = x[cr] - x[ar];
            double dy = x[cr + 1] - x[ar + 1];
            double dz = x[cr + 2] - x[ar + 2];
            double length = Js.Or(JsMath.Sqrt(dx * dx + dy * dy + dz * dz), 1);
            double ux = dx / length;
            double uy = dy / length;
            double uz = dz / length;
            double along = (x[br] - x[ar]) * ux + (x[br + 1] - x[ar + 1]) * uy + (x[br + 2] - x[ar + 2]) * uz;
            double bend = (x[br] - (x[ar] + ux * along)) * bendSide[0] + (x[br + 1] - (x[ar + 1] + uy * along)) * bendSide[1] + (x[br + 2] - (x[ar + 2] + uz * along)) * bendSide[2];
            // Straight is within range, for a limp man as for a standing one.
            double tolerance = -W.Joint.StraightAllowance;
            if (bend >= tolerance) return;
            // The joint bends by about twice the angle its offset makes over one bone.
            double overAngle = 2 * JsMath.Asin(Js.Min(1, (tolerance - bend) / lever));
            if (Strain(world, fighter, joint, overAngle)) return;
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            CorrectJoint(world.Tables, v, fighter, middle, 2, root, end, v.Scale(bendSide, tolerance - bend));
            v.Release(mark);
        }

        /// <summary>physics.js:7176 TWISTING's entry: a limb whose turn about its upper bone is held, and the joint that takes the strain.</summary>
        private sealed class TwistingLimb
        {
            public readonly string Kind;
            public readonly string Side;
            public readonly int Root;
            public readonly int Middle;
            public readonly int End;
            public readonly string Joint;

            public TwistingLimb(string kind, string side, int root, int middle, int end, string joint)
            {
                Kind = kind;
                Side = side;
                Root = root;
                Middle = middle;
                End = end;
                Joint = joint;
            }
        }

        private static readonly TwistingLimb LeftArm = new TwistingLimb("arm", "l", P.LShoulder, P.LElbow, P.LHand, "lElbow");
        private static readonly TwistingLimb LeftLeg = new TwistingLimb("leg", "l", P.LHip, P.LKnee, P.LFoot, "lKnee");
        private static readonly TwistingLimb RightArm = new TwistingLimb("arm", "r", P.RShoulder, P.RElbow, P.RHand, "rElbow");
        private static readonly TwistingLimb RightLeg = new TwistingLimb("leg", "r", P.RHip, P.RKnee, P.RFoot, "rKnee");

        // TWISTING, in its order (['l', 'r'].flatMap: the arm, then the leg, of each side).
        private const int TwistingCount = 4;
        private static TwistingLimb Twisting(int at) => at == 0 ? LeftArm : at == 1 ? LeftLeg : at == 2 ? RightArm : RightLeg;

        /// <summary>
        /// physics.js:7194 resistLimbTwist(world, fighter): past the comfortable range a forearm's or shin's spin about the upper bone
        /// further out is resisted (a share of it taken off each substep, all of it at the limit); past the limit a limb clear of the
        /// floor is eased back; wrenched on past it, the elbow or knee strains. Speeds, not positions.
        /// </summary>
        public static void ResistLimbTwist(World world, Fighter fighter)
        {
            Tables t = world.Tables;
            CfgWorldLimbTwist spec = t.Config.World.LimbTwist;
            // On his feet his muscles keep a limb in range; only its limit's ligaments resist.
            double band = fighter.State == FighterStates.Up ? spec.StandingBand : spec.SoftBand;
            PhysicsState scratch = world.Engine.Physics;
            V3Pool v = scratch.Vec;
            int mark = v.Mark();
            double[] pelvis = v.Point(fighter.X, P.Pelvis);
            double[] neck = v.Point(fighter.X, P.Neck);
            TrunkAxes armAxes = Joints.TrunkAxesInto(scratch.Vec.AxesA, pelvis, neck, v.Point(fighter.X, P.LShoulder), v.Point(fighter.X, P.RShoulder));
            TrunkAxes legAxes = Joints.TrunkAxesInto(scratch.Vec.AxesB, pelvis, neck, v.Point(fighter.X, P.LHip), v.Point(fighter.X, P.RHip));
            for (int at = 0; at < TwistingCount; at += 1)
            {
                TwistingLimb limb = Twisting(at);
                TrunkAxes axes = limb.Kind == "arm" ? armAxes : legAxes;
                if (axes == null || fighter.Broken.Contains(limb.Joint)) continue;
                int inner = v.Mark();
                double[] a = v.Point(fighter.X, limb.Root);
                double[] b = v.Point(fighter.X, limb.Middle);
                double[] c = v.Point(fighter.X, limb.End);
                LimbTurn turn = Joints.LimbTwistInto(scratch.Vec.TurnA, t, axes, limb.Kind, limb.Side, a, b, c);
                double excess = Joints.TwistExcessFast(t, limb.Kind, turn, band);
                if (excess == 0 || double.IsNaN(excess)) { v.Release(inner); continue; }
                double over = System.Math.Abs(excess);
                double[] axis = v.Normalize(v.Sub(b, a));
                double[] lower = v.Sub(c, b);
                double[] radial = v.Sub(lower, v.Scale(axis, V3.Dot(lower, axis)));
                double radius = V3.Length(radial);
                if (radius < 0.02) { v.Release(inner); continue; }
                // Spinning the lower bone about the upper turns the limb one for one: which way round takes it back into range.
                LimbTurn probed = Joints.LimbTwistInto(scratch.Vec.TurnB, t, axes, limb.Kind, limb.Side, a, b, v.Add(b, v.TurnAbout(lower, axis, 0.05)));
                if (probed == null) { v.Release(inner); continue; }
                double[] back = v.Scale(axis, -Js.Sign(excess) * Js.Or(Js.Sign(JsMath.Sin(probed.Twist - turn.Twist)), 1));
                double[] tangent = v.Scale(v.Cross(back, radial), 1 / radius);
                // The lower bone's own speed round the upper, back towards range (- out).
                double spin = V3.Dot(v.Sub(v.Point(fighter.V, limb.End), v.Point(fighter.V, limb.Middle)), tangent);
                // A limb only just bent has little twist to speak of: no step as it straightens, no strain.
                double bent = Js.Min(1, (turn.Bend - spec.From) / spec.From);
                if (over > band && bent >= 1 && -spin > spec.WrenchSpeed && Strain(world, fighter, limb.Joint, over - band - spec.BreakFurther)) { v.Release(inner); continue; }
                double push = Js.Max(0, -spin) * Js.Min(1, over / band) * bent * spec.ResistShare;
                // Past the limit and clear of the floor, eased back at a gentle speed (set, not added) by muscle; a limp limb only stops.
                if (!IsLimp(fighter) && over > band && c[1] > fighter.Radius[limb.End] + 0.01)
                {
                    push = Js.Max(push, Js.Min(spec.RestoreMax, spec.RestoreRate * (over - band)) * bent * radius - spin);
                }
                if (push < 1e-6) { v.Release(inner); continue; }
                // On the lower bone alone: the turn's other half is a torque about the upper bone's own length.
                for (int axisIndex = 0; axisIndex < 3; axisIndex += 1) fighter.V[limb.End * 3 + axisIndex] += tangent[axisIndex] * push;
                v.Release(inner);
            }
            v.Release(mark);
        }

        /// <summary>
        /// physics.js:7251 holdLimbTwist(fighter): a limp limb left turned past its limit is turned back towards it about its upper
        /// bone, a little each substep (WORLD.limbTwist.limpHold): a repositioning, the lower bone's length kept.
        /// </summary>
        private static void HoldLimbTwist(World world, Fighter fighter)
        {
            Tables t = world.Tables;
            CfgWorldLimbTwist spec = t.Config.World.LimbTwist;
            PhysicsState scratch = world.Engine.Physics;
            V3Pool v = scratch.Vec;
            int mark = v.Mark();
            double[] pelvis = v.Point(fighter.X, P.Pelvis);
            double[] neck = v.Point(fighter.X, P.Neck);
            TrunkAxes armAxes = Joints.TrunkAxesInto(scratch.Vec.AxesA, pelvis, neck, v.Point(fighter.X, P.LShoulder), v.Point(fighter.X, P.RShoulder));
            TrunkAxes legAxes = Joints.TrunkAxesInto(scratch.Vec.AxesB, pelvis, neck, v.Point(fighter.X, P.LHip), v.Point(fighter.X, P.RHip));
            for (int at = 0; at < TwistingCount; at += 1)
            {
                TwistingLimb limb = Twisting(at);
                TrunkAxes axes = limb.Kind == "arm" ? armAxes : legAxes;
                if (axes == null || fighter.Broken.Contains(limb.Joint)) continue;
                int inner = v.Mark();
                double[] a = v.Point(fighter.X, limb.Root);
                double[] b = v.Point(fighter.X, limb.Middle);
                double[] c = v.Point(fighter.X, limb.End);
                LimbTurn turn = Joints.LimbTwistInto(scratch.Vec.TurnA, t, axes, limb.Kind, limb.Side, a, b, c);
                double excess = Joints.TwistExcessFast(t, limb.Kind, turn, 0);
                if (excess == 0 || double.IsNaN(excess)) { v.Release(inner); continue; }
                double bent = Js.Min(1, (turn.Bend - spec.From) / spec.From);
                double[] axis = v.Normalize(v.Sub(b, a));
                double[] lower = v.Sub(c, b);
                LimbTurn probed = Joints.LimbTwistInto(scratch.Vec.TurnB, t, axes, limb.Kind, limb.Side, a, b, v.Add(b, v.TurnAbout(lower, axis, 0.05)));
                if (probed == null) { v.Release(inner); continue; }
                double back = -Js.Sign(excess) * Js.Or(Js.Sign(JsMath.Sin(probed.Twist - turn.Twist)), 1);
                CorrectJoint(t, v, fighter, limb.End, 0, 0, 0, v.Sub(v.TurnAbout(lower, axis, back * Js.Min(spec.LimpHold, System.Math.Abs(excess)) * bent), lower));
                v.Release(inner);
            }
            v.Release(mark);
        }

        /// <summary>
        /// physics.js:7285 lockHead(fighter, trunkUp, leftward): a head locked to the trunk (a jousting helm bolted to the breastplate) is
        /// put back where the trunk carries it (pose.js lockedHead), the correction shared by head and upper trunk by their masses.
        /// </summary>
        private static void LockHead(Tables t, V3Pool v, Fighter fighter, double[] trunkUp, double[] leftward)
        {
            int mark = v.Mark();
            double[] neck = v.Point(fighter.X, P.Neck);
            double[] forward = v.Normalize(v.Cross(trunkUp, leftward));
            double restLean = SolverPending.StyleStanceLean(t, fighter) ?? t.Config.World.HeadLock.RestLean;
            double[] delta = v.Sub(Pose.LockedHead(v, fighter.Body, neck, trunkUp, forward, restLean), v.Point(fighter.X, P.Head));
            if (V3.Length(delta) < 1e-9) { v.Release(mark); return; }
            // carriers = [P.neck, P.lShoulder, P.rShoulder]
            double headWeight = fighter.InvMass[P.Head];
            double trunkWeight = 1 / (0 + 1 / fighter.InvMass[P.Neck] + 1 / fighter.InvMass[P.LShoulder] + 1 / fighter.InvMass[P.RShoulder]);
            double share = headWeight / (headWeight + trunkWeight);
            bool reposition = IsLimp(fighter) || fighter.State == FighterStates.Rising;
            for (int pass = 0; pass < (reposition ? 2 : 1); pass += 1)
            {
                double[] array = pass == 0 ? fighter.X : fighter.Prev;
                for (int axis = 0; axis < 3; axis += 1)
                {
                    array[P.Head * 3 + axis] += delta[axis] * share;
                    array[P.Neck * 3 + axis] -= delta[axis] * (1 - share);
                    array[P.LShoulder * 3 + axis] -= delta[axis] * (1 - share);
                    array[P.RShoulder * 3 + axis] -= delta[axis] * (1 - share);
                }
            }
            v.Release(mark);
        }

        /// <summary>physics.js:7305 coneLimit(world, fighter, joint, pivot, tip, axis, limit): the tip stays within `limit` radians of `axis` about the pivot.</summary>
        private static void ConeLimit(World world, Fighter fighter, string joint, int pivot, int tip, double[] axis, double limit)
        {
            if (joint != null && fighter.Broken.Contains(joint)) return;
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            double[] origin = v.Point(fighter.X, pivot);
            double[] offset = v.Sub(v.Point(fighter.X, tip), origin);
            double length = V3.Length(offset);
            if (length < 1e-9) { v.Release(mark); return; }
            double angle = JsMath.Acos(Js.Max(-1, Js.Min(1, V3.Dot(offset, axis) / length)));
            if (angle <= limit) { v.Release(mark); return; }
            if (joint != null && Strain(world, fighter, joint, angle - limit)) { v.Release(mark); return; }
            double[] sideways = v.Normalize(v.Sub(offset, v.Scale(axis, V3.Dot(offset, axis))));
            double[] limited = v.Add(v.Scale(axis, JsMath.Cos(limit) * length), v.Scale(sideways, JsMath.Sin(limit) * length));
            CorrectJoint(world.Tables, v, fighter, tip, 1, pivot, 0, v.Sub(limited, offset));
            v.Release(mark);
        }

        /// <summary>
        /// Whether something outside a man loads him now, so that a joint of his held past its range is being wrenched and not merely stopped: a blow
        /// or a hoof on him within Anatomy.LoadLasts, a hold he is in (either way), or a press bearing on him. His own muscles, his pose, his own trunk
        /// in the way of his arm, the floor under him lying still and his other joints' stops are none of them a wrench; a fall's landing breaks by
        /// its speed (Ground.cs), a blow, a tread or a crash by its own harm (Wounds).
        /// </summary>
        private static bool LoadedFromOutside(World world, Fighter fighter)
        {
            double since = world.Time - Anatomy.LoadLasts;
            double[] hitAt = fighter.HitAt;
            for (int i = 0; i < hitAt.Length; i += 1) if (hitAt[i] > since) return true;
            if (fighter.TrampledAt > since) return true;
            if (fighter.Clinch != null || fighter.Pin != null || fighter.Caught != null) return true;
            if (fighter.Press != null && fighter.Press.Knock > 0) return true;
            List<Fighter> fighters = world.Fighters;
            for (int i = 0; i < fighters.Count; i += 1)
            {
                Fighter other = fighters[i];
                if ((other.Clinch != null && other.Clinch.Target == fighter.Id) || (other.Pin != null && other.Pin.Target == fighter.Id)) return true;
            }
            return false;
        }

        /// <summary>physics.js:7320 breakAngleFor(joint): how far past its range a joint can be wrenched before it gives.</summary>
        private static double BreakAngleFor(Tables t, string joint) => t.Config.World.Joint.BreakAngles.Num(joint) ?? t.Config.World.Joint.BreakAngle;

        /// <summary>
        /// physics.js:7329 strain(world, fighter, joint, overAngle): angle held past the breaking point, times how long (fighter.limitStep),
        /// leaking away (solveJointLimits). True if the joint broke.
        /// </summary>
        private static bool Strain(World world, Fighter fighter, string joint, double overAngle)
        {
            Tables t = world.Tables;
            CfgWorld W = t.Config.World;
            if (fighter.State == FighterStates.Rising) return false;
            // A range is a stop, never a wrench (Body/Anatomy.cs): no strain on a man nothing outside him loads.
            if (!LoadedFromOutside(world, fighter)) return false;
            // Just down from a jump, the landing has said what it did to his bones (jump.js jumpLanding).
            double? jumpLandedAt = SolverPending.JumpLandedAt(fighter);
            if (jumpLandedAt != null && LegJoint(joint))
            {
                double since = world.Time - jumpLandedAt.Value;
                if (since < W.Jump.Land.Grace || (fighter.State == FighterStates.Down && since < W.Jump.Land.DownGrace)) return false;
            }
            double h = Js.Coalesce(fighter.LimitStep, double.NaN);
            OrderedMap<string, double> strains = fighter.Strain ?? (fighter.Strain = new OrderedMap<string, double>(jsObjectKeys: true));
            double past = Js.Max(0, overAngle - BreakAngleFor(t, joint));
            strains[joint] = (strains.TryGetValue(joint, out double held) ? held : 0) + past * h;
            if (strains[joint] <= W.Joint.StrainToBreak) return false;
            BreakJoint(world, fighter, joint);
            return true;
        }

        // physics.js:7346 LEG_JOINTS.
        private static bool LegJoint(string joint) => joint == "lKnee" || joint == "rKnee" || joint == "lHip" || joint == "rHip";

        // physics.js:7349 LIMP_BELOW: what hangs off each joint, the particles whose muscles die with it, added in order.
        private static void LimpBelow(Fighter fighter, string joint)
        {
            switch (joint)
            {
                case "lElbow": fighter.Limp.Add(P.LHand); return;
                case "rElbow": fighter.Limp.Add(P.RHand); return;
                case "lKnee": fighter.Limp.Add(P.LFoot); return;
                case "rKnee": fighter.Limp.Add(P.RFoot); return;
                case "lHip": fighter.Limp.Add(P.LKnee); fighter.Limp.Add(P.LFoot); return;
                case "rHip": fighter.Limp.Add(P.RKnee); fighter.Limp.Add(P.RFoot); return;
                case "neck": fighter.Limp.Add(P.Head); return;
                default: throw new System.ArgumentException("LIMP_BELOW has no " + joint);
            }
        }

        /// <summary>
        /// physics.js:7362 breakJoint(world, fighter, joint, segment = null): a joint gives: no more limit, no more muscle below it. The
        /// neck ends the fight; an arm hangs (fitToHands), a leg drops him (fallMaimed); the shock of it, and the vessel torn where an
        /// edge had cut into it.
        /// </summary>
        public static void BreakJoint(World world, Fighter fighter, string joint, string segment = null)
        {
            Tables t = world.Tables;
            CfgWorld W = t.Config.World;
            fighter.Broken.Add(joint);
            // The bone broken (the segment's, or the limb's own below the joint): what an edge then has left to cut.
            if (fighter.Fractured == null) fighter.Fractured = new OrderedSet<string>();
            fighter.Fractured.Add(segment ?? t.JointSegments[joint][0]);
            LimpBelow(fighter, joint);
            string first = t.JointSegments[joint][0];
            fighter.Damage[first] = Js.Max(fighter.Damage.TryGetValue(first, out double was) ? was : 0, 1);
            bool ending = joint == "neck";
            var broke = new SimEvent { Time = world.Time, Kind = "broken", Fighter = fighter.Id, Joint = joint, Effects = new List<string> { JointName(joint) + " broken" + (ending ? " — cannot continue" : "") } };
            world.Events.Add(broke);
            int particle = System.Array.IndexOf(t.Body.Particles, joint);
            if (SolverPending.HasEar(world) && particle >= 0) SolverPending.SoundWound(world, fighter, "bone", 1, particle);
            fighter.DamageVersion += 1;
            if (ending && fighter.State != FighterStates.Out)
            {
                fighter.State = FighterStates.Down;
                fighter.Punch = null;
                fighter.JsSet("punch");
                fighter.Rush = null;
                fighter.JsSet("rush");
                fighter.Clinch = null;
                fighter.JsSet("clinch");
                fighter.Knockdowns = Js.Max(fighter.Knockdowns, W.KnockdownsToStop);
                fighter.DownTimer = Js.Min(Js.Or(fighter.DownTimer, double.PositiveInfinity), W.Joint.BrokenDownSeconds);
                SolverPending.DropWeapon(world, fighter, "dropped");
                return;
            }
            // The shield arm broken: it cannot hold it; nor the off hand's blade, nor the weapon of a hand gone.
            SolverPending.FitToHands(world, fighter);
            if (!joint.EndsWith("Elbow", System.StringComparison.Ordinal)) FallMaimed(t, fighter);
            if (fighter.State == FighterStates.Out || fighter.Body.Gear.Machine) return;
            string level = Hacs.Sim.Body.Maiming.BrokenLevel(joint);
            // Cut into by an edge or a point there, then broken: the vessel torn.
            string[] segments = t.JointSegments[joint];
            bool cut = false;
            for (int at = 0; at < segments.Length && !cut; at += 1) cut = fighter.CutParts != null && fighter.CutParts.Contains(segments[at]);
            if (cut)
            {
                Hacs.Sim.Body.Maiming.OpenArtery(t, fighter, level, world.Rng.Next, true);
                broke.Effects.Add("bleeding hard");
            }
            MaimShock(world, fighter, Hacs.Sim.Body.Maiming.ShockOf(t, fighter, level, true));
        }

        /// <summary>physics.js:7397 fallMaimed(fighter): a leg gone under him: down, the blow he was making lost; up again on his knees (the rise).</summary>
        public static void FallMaimed(Tables t, Fighter fighter)
        {
            if (fighter.Mount != null || (fighter.State != FighterStates.Up && fighter.State != FighterStates.Rising)) return;
            fighter.State = FighterStates.Down;
            fighter.Punch = null;
            fighter.JsSet("punch");
            fighter.Rush = null;
            fighter.JsSet("rush");
            fighter.Clinch = null;
            fighter.JsSet("clinch");
            fighter.Rise = null;
            fighter.JsSet("rise"); // physics.js:7403 `fighter.rise = null` (E4b key log)
            fighter.Knockdowns += 1;
            fighter.DownTimer = Js.Min(Js.Or(fighter.DownTimer, double.PositiveInfinity), t.Config.World.Joint.BrokenDownSeconds);
        }

        /// <summary>physics.js:7409 maimShock(world, fighter, amount): the shock of a limb lost (maiming.js feelShock); the man played, stunned a moment.</summary>
        public static void MaimShock(World world, Fighter fighter, double amount)
        {
            Hacs.Sim.Body.Maiming.FeelShock(world.Tables, fighter, amount, world.Time);
            if (fighter.Player == true) fighter.Stun = Js.Max(fighter.Stun, Hacs.Sim.Body.Maiming.PlayerStun(world.Tables, fighter, amount));
        }

        /// <summary>physics.js:7418 fightFromGround(world, fighter): a leg gone and his nerve held: on his knees, in the fight; if he breaks he crawls away.</summary>
        public static void FightFromGround(World world, Fighter fighter)
        {
            fighter.CrawlChosen = true;
            fighter.GroundFight = true;
            if (!SolverPending.StartCrawl(world, fighter, "fights on from the ground", true))
            {
                fighter.CrawlChosen = false;
                fighter.GroundFight = false;
            }
        }

        /// <summary>physics.js:7427 JOINT_SEGMENTS, as Tables.JointSegments holds it (a JS object: its key order).</summary>
        public static OrderedMap<string, string[]> JointSegmentsTable()
        {
            var table = new OrderedMap<string, string[]>(jsObjectKeys: true);
            table["lElbow"] = new[] { "lForearm", "lUpperArm" };
            table["rElbow"] = new[] { "rForearm", "rUpperArm" };
            table["lKnee"] = new[] { "lShank", "lThigh" };
            table["rKnee"] = new[] { "rShank", "rThigh" };
            table["lHip"] = new[] { "lThigh" };
            table["rHip"] = new[] { "rThigh" };
            table["neck"] = new[] { "head" };
            return table;
        }

        /// <summary>physics.js:7433 jointName(joint): "left elbow", "neck": the side spelled out, `/^[lr](?=[A-Z])/` dropped, lower case.</summary>
        public static string JointName(string joint)
        {
            string side = joint.Length > 0 && joint[0] == 'l' ? "left " : joint.Length > 0 && joint[0] == 'r' ? "right " : "";
            bool sided = joint.Length > 1 && (joint[0] == 'l' || joint[0] == 'r') && joint[1] >= 'A' && joint[1] <= 'Z';
            return side + (sided ? joint.Substring(1) : joint).ToLowerInvariant();
        }

        /// <summary>physics.js:7438 foldLimit(fighter, rootIndex, endIndex, minimum): a limb folds no closer than `minimum` from its root to its end.</summary>
        private static void FoldLimit(Tables t, V3Pool v, Fighter fighter, int rootIndex, int endIndex, double minimum)
        {
            int mark = v.Mark();
            double[] offset = v.Sub(v.Point(fighter.X, endIndex), v.Point(fighter.X, rootIndex));
            double distance = V3.Length(offset);
            if (distance >= minimum || distance < 1e-9) { v.Release(mark); return; }
            CorrectJoint(t, v, fighter, endIndex, 1, rootIndex, 0, v.Scale(offset, (minimum - distance) / distance));
            v.Release(mark);
        }
    }
}
