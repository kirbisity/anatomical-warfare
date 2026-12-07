// physics.js:6831-7443 (slice C7.2): the body held together and folding as a body folds. The XPBD distance constraints
// (solveConstraints), the joint limits (solveJointLimits: hinges, cones, the shoulder's range, folds, the head, the spine's twist,
// the limbs kept out of the trunk), correctJoint and stopAtLimits, a limp body's tone, settling and sleep, the limbs' turn about
// their upper bones (resistLimbTwist, holdLimbTwist), and a joint forced past its range: strain, breakJoint and what follows.
// (collideTerrain and lostToSea, :7445-7526, are the ground's: Ground.cs (GroundContact), the boundary moved by those two functions.)
// Particle lists the source writes as array literals (`[P.pelvis, P.neck]`) are fresh arrays here too: a limp body's correctJoint
// keeps them in fighter.atLimits, where the snapshot sees each as its own.
using System.Collections.Generic;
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
        private static void CorrectJoint(Tables t, Fighter fighter, int index, double[] others, double[] delta)
        {
            double size = V3.Length(delta);
            if (size < 1e-9) return;
            // A limp body has no kick to protect: its limits hold as firmly as ligaments do.
            double step = fighter.State == FighterStates.Up ? t.Config.World.LimitStep : t.Config.World.LimitStepLimp;
            double[] capped = size > step ? V3.Scale(delta, step / size) : delta;
            var weights = new double[1 + others.Length];
            weights[0] = fighter.InvMass[index];
            for (int order = 0; order < others.Length; order += 1) weights[order + 1] = fighter.InvMass[(int)others[order]] / others.Length;
            double total = 0;
            for (int order = 0; order < weights.Length; order += 1) total = total + weights[order];
            // A limp body's limits only reposition (getting up too: a body unfolding from a heap breaks several limits at once).
            bool reposition = IsLimp(fighter) || fighter.State == FighterStates.Rising;
            for (int pass = 0; pass < (reposition ? 2 : 1); pass += 1)
            {
                double[] array = pass == 0 ? fighter.X : fighter.Prev;
                for (int axis = 0; axis < 3; axis += 1) array[index * 3 + axis] += capped[axis] * (weights[0] / total);
                for (int order = 0; order < others.Length; order += 1)
                {
                    int other = (int)others[order];
                    for (int axis = 0; axis < 3; axis += 1) array[other * 3 + axis] -= capped[axis] * (weights[order + 1] / total);
                }
            }
            // ...and, repositioned, its motion into the limit is kept: noted here, stopped once the substep's speeds are known.
            if (reposition)
            {
                if (fighter.AtLimits == null) fighter.AtLimits = new List<JointAtLimit>();
                fighter.AtLimits.Add(new JointAtLimit { Index = index, Others = others, Normal = V3.Scale(capped, 1 / V3.Length(capped)) });
            }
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
            double[] pelvis = SolverPending.Point(fighter.X, P.Pelvis);
            double[] neck = SolverPending.Point(fighter.X, P.Neck);
            double[] trunkUp = V3.Normalize(V3.Sub(neck, pelvis));
            double[] across = V3.Sub(SolverPending.Point(fighter.X, P.LHip), SolverPending.Point(fighter.X, P.RHip));
            double[] leftward = V3.Normalize(V3.Sub(SolverPending.Point(fighter.X, P.LShoulder), SolverPending.Point(fighter.X, P.RShoulder)));
            // Local axes are x forward, y up, z left, so forward = up x left. Hips edge-on to the trunk have no forward to bend towards.
            double[] forwardRaw = V3.Cross(trunkUp, across);
            bool hingeDefined = V3.Length(forwardRaw) > 0.3 * V3.Length(across);
            double[] forward = V3.Normalize(forwardRaw);
            Lengths L = fighter.Body.Lengths;
            // Running, a knee bends forward along his way, not the pelvis's front.
            double[] kneeForward = fighter.RunPose > 0 ? V3.Normalize(V3.Lerp(forward, RunForward(fighter, trunkUp), fighter.RunPose.Value)) : forward;
            // The shoulders' own frame: the upper arm's range is measured in it.
            TrunkAxes shoulderAxes = limp ? null : Joints.TrunkAxes(pelvis, neck, SolverPending.Point(fighter.X, P.LShoulder), SolverPending.Point(fighter.X, P.RShoulder));
            CfgWorldJointShoulder shoulderRange = Joints.ShoulderRangeOf(t, fighter.Body);

            for (int at = 0; at < 2; at += 1)
            {
                string side = at == 0 ? "l" : "r";
                double sign = side == "l" ? 1 : -1;
                // Knees bend only forward.
                if (hingeDefined) Hinge(world, fighter, side == "l" ? "lKnee" : "rKnee", Hip(side), Knee(side), Foot(side), kneeForward, L.Shank);
                // Elbows bend only towards their natural side; an arm on a weapon bends down and out, never back.
                bool weaponArm = fighter.Intent.WeaponArms != null && fighter.Intent.WeaponArms.Contains(side);
                double[] elbowSide = V3.Normalize(V3.Add(V3.Add(V3.Scale(forward, weaponArm ? 0.15 : -0.4), V3.Scale(trunkUp, -1)), V3.Scale(leftward, 0.5 * sign)));
                if (hingeDefined) Hinge(world, fighter, side == "l" ? "lElbow" : "rElbow", Shoulder(side), Elbow(side), Hand(side), elbowSide, L.ForearmToFist);
                // Hips: the thigh swings within a cone about straight down.
                ConeLimit(world, fighter, side == "l" ? "lHip" : "rHip", Hip(side), Knee(side), V3.Scale(trunkUp, -1), limp ? W.Ragdoll.HipCone : W.Joint.HipCone);
                if (limp) ConeLimit(world, fighter, null, Shoulder(side), Elbow(side), V3.Scale(trunkUp, -1), W.Ragdoll.ShoulderCone);
                else if (shoulderAxes != null) HoldShoulder(t, fighter, side, shoulderAxes, shoulderRange);
                FoldLimit(t, fighter, Hip(side), Foot(side), W.MinFold.Leg);
                FoldLimit(t, fighter, Shoulder(side), Hand(side), W.MinFold.Arm);
            }
            if (fighter.Body.Gear.HeadLocked) LockHead(t, fighter, trunkUp, leftward);
            else ConeLimit(world, fighter, "neck", P.Neck, P.Head, trunkUp, limp ? W.Ragdoll.HeadCone : W.HeadCone);
            TwistLimit(t, fighter, trunkUp, limp ? W.Ragdoll.SpineTwist : W.SpineTwist);
            // Getting up, a body still unfolding keeps its limbs out of its trunk as a limp one does.
            if (limp) HoldLimbTwist(t, fighter);
            // A limp body's limits reposition its parts; the bones they stretched are set back the same way. Its limbs are then kept
            // out of its trunk, last, so nothing pulls them back in.
            if (limp) SolveConstraints(fighter, h, true);
            if (limp || fighter.State == FighterStates.Rising) KeepOutOfTrunk(t, fighter);
            else KeepArmsOffRibs(t, fighter);
        }

        /// <summary>
        /// physics.js:6997 holdShoulder(fighter, side, axes, range): an upper arm pointing further behind the trunk than the joint goes
        /// is turned forward about the shoulder to the edge of its range, the forearm carried with it (correctJoint's caps).
        /// </summary>
        private static void HoldShoulder(Tables t, Fighter fighter, string side, TrunkAxes axes, CfgWorldJointShoulder range)
        {
            double[] shoulder = SolverPending.Point(fighter.X, Shoulder(side));
            double[] upper = V3.Sub(SolverPending.Point(fighter.X, Elbow(side)), shoulder);
            double length = V3.Length(upper);
            if (length < 1e-6) return;
            double along = V3.Dot(upper, axes.Forward) / length;
            double elevation = JsMath.Asin(Js.Max(-1, Js.Min(1, V3.Dot(upper, axes.Up) / length)));
            double limit = Joints.ShoulderBehindLimit(range, elevation);
            if (JsMath.Asin(Js.Max(-1, Js.Min(1, -along))) <= limit) return;
            // The same way out from the trunk (up and across kept in proportion), brought forward to the limit.
            double[] rest = V3.Sub(upper, V3.Scale(axes.Forward, along * length));
            if (V3.Length(rest) < 1e-6) return;
            double[] limited = V3.Scale(V3.Add(V3.Scale(axes.Forward, -JsMath.Sin(limit)), V3.Scale(V3.Normalize(rest), JsMath.Cos(limit))), length);
            // The turn that takes the upper arm there, given to the forearm too.
            double[] axis = V3.Cross(upper, limited);
            double sin = V3.Length(axis) / (length * length);
            if (sin < 1e-6) return;
            double angle = JsMath.Atan2(sin, V3.Dot(upper, limited) / (length * length));
            double[] unit = V3.Normalize(axis);
            int hand = Hand(side);
            double[] lower = V3.Sub(SolverPending.Point(fighter.X, hand), SolverPending.Point(fighter.X, Elbow(side)));
            CorrectJoint(t, fighter, Elbow(side), new double[] { Shoulder(side) }, V3.Sub(limited, upper));
            double[] elbow = SolverPending.Point(fighter.X, Elbow(side));
            CorrectJoint(t, fighter, hand, new double[0], V3.Sub(V3.Add(elbow, Joints.TurnAbout(lower, unit, angle)), SolverPending.Point(fighter.X, hand)));
        }

        // keepArmsOffRibs' ['lElbow', 'rElbow', 'lHand', 'rHand'] and keepOutOfTrunk's ['head', 'lElbow', ..., 'rFoot'], in order.
        private static int OffRibs(int at) => at == 0 ? P.LElbow : at == 1 ? P.RElbow : at == 2 ? P.LHand : P.RHand;
        private static int OutOfTrunk(int at)
        {
            switch (at)
            {
                case 0: return P.Head;
                case 1: return P.LElbow;
                case 2: return P.RElbow;
                case 3: return P.LHand;
                case 4: return P.RHand;
                case 5: return P.LKnee;
                case 6: return P.RKnee;
                case 7: return P.LFoot;
                default: return P.RFoot;
            }
        }

        /// <summary>physics.js:7027 keepArmsOffRibs(fighter): standing, elbows and hands stay outside the lean trunk by half the arm's own thickness.</summary>
        private static void KeepArmsOffRibs(Tables t, Fighter fighter)
        {
            double[] pelvis = SolverPending.Point(fighter.X, P.Pelvis);
            double[] axis = V3.Sub(SolverPending.Point(fighter.X, P.Neck), pelvis);
            double length = V3.Length(axis);
            OrderedMap<string, Segment> segments = fighter.Body.Segments;
            double radius = segments["trunk"].MuscleRadius + 0.5 * segments["lUpperArm"].SkinRadius;
            for (int at = 0; at < 4; at += 1)
            {
                int index = OffRibs(at);
                double[] offset = V3.Sub(SolverPending.Point(fighter.X, index), pelvis);
                double along = V3.Dot(offset, axis) / length;
                if (along < 0.04 || along > length - 0.04) continue;
                double[] radial = V3.Sub(offset, V3.Scale(axis, along / length));
                double distance = V3.Length(radial);
                if (distance >= radius || distance < 1e-6) continue;
                CorrectJoint(t, fighter, index, new double[] { P.Pelvis, P.Neck }, V3.Scale(radial, (radius - distance) / distance));
            }
        }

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
            fighter.StillFor = fastest < t.Config.World.Ragdoll.SleepSpeed ? Js.Coalesce(fighter.StillFor, 0) + h : 0;
        }

        /// <summary>physics.js:7080 asleep(fighter): gone, or limp and lying still long enough to stop simulating it.</summary>
        public static bool Asleep(Tables t, Fighter fighter) => Gone(t, fighter) || (IsLimp(fighter) && Js.Coalesce(fighter.StillFor, 0) > t.Config.World.Ragdoll.SleepSeconds);

        /// <summary>physics.js:7085 gone(fighter): dormant, or out longer than WORLD.goneSeconds.</summary>
        public static bool Gone(Tables t, Fighter fighter) => fighter.Dormant == true || (fighter.State == FighterStates.Out && Js.Coalesce(fighter.OutFor, 0) > t.Config.World.GoneSeconds);

        /// <summary>physics.js:7090 twistLimit(fighter, trunkUp, limit): hips and shoulders turn against each other about the trunk by at most `limit`.</summary>
        private static void TwistLimit(Tables t, Fighter fighter, double[] trunkUp, double limit)
        {
            double[] hips = Flat(fighter, trunkUp, P.LHip, P.RHip);
            double[] shoulders = Flat(fighter, trunkUp, P.LShoulder, P.RShoulder);
            if (V3.Length(hips) < 1e-6 || V3.Length(shoulders) < 1e-6) return;
            double angle = JsMath.Atan2(V3.Dot(V3.Cross(V3.Normalize(hips), V3.Normalize(shoulders)), trunkUp), V3.Dot(V3.Normalize(hips), V3.Normalize(shoulders)));
            double excess = System.Math.Abs(angle) - limit;
            if (excess <= 0) return;
            // Turn each end half the excess towards the other, about its own centre.
            double sign = Js.Sign(angle);
            TurnEnds(t, fighter, trunkUp, P.LHip, P.RHip, P.Pelvis, (sign * excess) / 2);
            TurnEnds(t, fighter, trunkUp, P.LShoulder, P.RShoulder, P.Neck, (-sign * excess) / 2);
        }

        // twistLimit's `flat(left, right)`: the line across, flattened onto the plane square to the trunk.
        private static double[] Flat(Fighter fighter, double[] trunkUp, int left, int right)
        {
            double[] across = V3.Sub(SolverPending.Point(fighter.X, left), SolverPending.Point(fighter.X, right));
            return V3.Sub(across, V3.Scale(trunkUp, V3.Dot(across, trunkUp)));
        }

        // twistLimit's `turn(left, right, centre, amount)`: each end turned about the trunk's axis through its centre.
        private static void TurnEnds(Tables t, Fighter fighter, double[] trunkUp, int left, int right, int centre, double amount)
        {
            for (int at = 0; at < 2; at += 1)
            {
                int index = at == 0 ? left : right;
                double[] offset = V3.Sub(SolverPending.Point(fighter.X, index), SolverPending.Point(fighter.X, centre));
                double[] radial = V3.Sub(offset, V3.Scale(trunkUp, V3.Dot(offset, trunkUp)));
                // Turned, not pushed along the tangent: a push lengthens the hips and shoulders, and the bones' pull back is speed.
                CorrectJoint(t, fighter, index, new double[] { centre }, V3.Sub(Joints.TurnAbout(radial, trunkUp, amount), radial));
            }
        }

        /// <summary>physics.js:7117 keepOutOfTrunk(fighter): hands, elbows, knees, feet and head lie against the trunk, not inside it.</summary>
        private static void KeepOutOfTrunk(Tables t, Fighter fighter)
        {
            double[] pelvis = SolverPending.Point(fighter.X, P.Pelvis);
            double[] neck = SolverPending.Point(fighter.X, P.Neck);
            double[] axis = V3.Sub(neck, pelvis);
            double length = V3.Length(axis);
            double radius = fighter.Body.Segments["trunk"].SkinRadius * t.Config.World.Ragdoll.BodyClearance;
            for (int at = 0; at < 9; at += 1)
            {
                int index = OutOfTrunk(at);
                double[] offset = V3.Sub(SolverPending.Point(fighter.X, index), pelvis);
                double along = V3.Dot(offset, axis) / length;
                if (along < 0.04 || along > length - 0.04) continue;
                double[] radial = V3.Sub(offset, V3.Scale(axis, along / length));
                double distance = V3.Length(radial);
                if (distance >= radius || distance < 1e-6) continue;
                CorrectJoint(t, fighter, index, new double[] { P.Pelvis, P.Neck }, V3.Scale(radial, (radius - distance) / distance));
            }
        }

        /// <summary>physics.js:7136 runForward(fighter, trunkUp): his way (the facing), square to his trunk: the front of a runner's knees.</summary>
        private static double[] RunForward(Fighter fighter, double[] trunkUp)
        {
            double[] ahead = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            return V3.Normalize(V3.Sub(ahead, V3.Scale(trunkUp, V3.Dot(ahead, trunkUp))));
        }

        /// <summary>
        /// physics.js:7145 hinge(world, fighter, joint, root, middle, end, bendSide, lever): the middle joint may not cross the root-end line
        /// to the wrong side (past WORLD.joint.straightAllowance; limp, past ragdoll.hingeSlack).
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
            // Straight is within range; limp, only a clear hyperextension is held.
            double tolerance = IsLimp(fighter) ? -W.Ragdoll.HingeSlack : -W.Joint.StraightAllowance;
            if (bend >= tolerance) return;
            // The joint bends by about twice the angle its offset makes over one bone.
            double overAngle = 2 * JsMath.Asin(Js.Min(1, (tolerance - bend) / lever));
            if (Strain(world, fighter, joint, overAngle)) return;
            CorrectJoint(world.Tables, fighter, middle, new double[] { root, end }, V3.Scale(bendSide, tolerance - bend));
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
            double[] pelvis = SolverPending.Point(fighter.X, P.Pelvis);
            double[] neck = SolverPending.Point(fighter.X, P.Neck);
            TrunkAxes armAxes = Joints.TrunkAxes(pelvis, neck, SolverPending.Point(fighter.X, P.LShoulder), SolverPending.Point(fighter.X, P.RShoulder));
            TrunkAxes legAxes = Joints.TrunkAxes(pelvis, neck, SolverPending.Point(fighter.X, P.LHip), SolverPending.Point(fighter.X, P.RHip));
            for (int at = 0; at < TwistingCount; at += 1)
            {
                TwistingLimb limb = Twisting(at);
                TrunkAxes axes = limb.Kind == "arm" ? armAxes : legAxes;
                if (axes == null || fighter.Broken.Contains(limb.Joint)) continue;
                double[] a = SolverPending.Point(fighter.X, limb.Root);
                double[] b = SolverPending.Point(fighter.X, limb.Middle);
                double[] c = SolverPending.Point(fighter.X, limb.End);
                LimbTurn turn = Joints.LimbTwist(t, axes, limb.Kind, limb.Side, a, b, c);
                double excess = Joints.TwistExcess(t, limb.Kind, turn, band);
                if (excess == 0 || double.IsNaN(excess)) continue;
                double over = System.Math.Abs(excess);
                double[] axis = V3.Normalize(V3.Sub(b, a));
                double[] lower = V3.Sub(c, b);
                double[] radial = V3.Sub(lower, V3.Scale(axis, V3.Dot(lower, axis)));
                double radius = V3.Length(radial);
                if (radius < 0.02) continue;
                // Spinning the lower bone about the upper turns the limb one for one: which way round takes it back into range.
                LimbTurn probed = Joints.LimbTwist(t, axes, limb.Kind, limb.Side, a, b, V3.Add(b, Joints.TurnAbout(lower, axis, 0.05)));
                if (probed == null) continue;
                double[] back = V3.Scale(axis, -Js.Sign(excess) * Js.Or(Js.Sign(JsMath.Sin(probed.Twist - turn.Twist)), 1));
                double[] tangent = V3.Scale(V3.Cross(back, radial), 1 / radius);
                // The lower bone's own speed round the upper, back towards range (- out).
                double spin = V3.Dot(V3.Sub(SolverPending.Point(fighter.V, limb.End), SolverPending.Point(fighter.V, limb.Middle)), tangent);
                // A limb only just bent has little twist to speak of: no step as it straightens, no strain.
                double bent = Js.Min(1, (turn.Bend - spec.From) / spec.From);
                if (over > band && bent >= 1 && -spin > spec.WrenchSpeed && Strain(world, fighter, limb.Joint, over - band - spec.BreakFurther)) continue;
                double push = Js.Max(0, -spin) * Js.Min(1, over / band) * bent * spec.ResistShare;
                // Past the limit and clear of the floor, eased back at a gentle speed (set, not added) by muscle; a limp limb only stops.
                if (!IsLimp(fighter) && over > band && c[1] > fighter.Radius[limb.End] + 0.01)
                {
                    push = Js.Max(push, Js.Min(spec.RestoreMax, spec.RestoreRate * (over - band)) * bent * radius - spin);
                }
                if (push < 1e-6) continue;
                // On the lower bone alone: the turn's other half is a torque about the upper bone's own length.
                for (int axisIndex = 0; axisIndex < 3; axisIndex += 1) fighter.V[limb.End * 3 + axisIndex] += tangent[axisIndex] * push;
            }
        }

        /// <summary>
        /// physics.js:7251 holdLimbTwist(fighter): a limp limb left turned past its limit is turned back towards it about its upper
        /// bone, a little each substep (WORLD.limbTwist.limpHold): a repositioning, the lower bone's length kept.
        /// </summary>
        private static void HoldLimbTwist(Tables t, Fighter fighter)
        {
            CfgWorldLimbTwist spec = t.Config.World.LimbTwist;
            double[] pelvis = SolverPending.Point(fighter.X, P.Pelvis);
            double[] neck = SolverPending.Point(fighter.X, P.Neck);
            TrunkAxes armAxes = Joints.TrunkAxes(pelvis, neck, SolverPending.Point(fighter.X, P.LShoulder), SolverPending.Point(fighter.X, P.RShoulder));
            TrunkAxes legAxes = Joints.TrunkAxes(pelvis, neck, SolverPending.Point(fighter.X, P.LHip), SolverPending.Point(fighter.X, P.RHip));
            for (int at = 0; at < TwistingCount; at += 1)
            {
                TwistingLimb limb = Twisting(at);
                TrunkAxes axes = limb.Kind == "arm" ? armAxes : legAxes;
                if (axes == null || fighter.Broken.Contains(limb.Joint)) continue;
                double[] a = SolverPending.Point(fighter.X, limb.Root);
                double[] b = SolverPending.Point(fighter.X, limb.Middle);
                double[] c = SolverPending.Point(fighter.X, limb.End);
                LimbTurn turn = Joints.LimbTwist(t, axes, limb.Kind, limb.Side, a, b, c);
                double excess = Joints.TwistExcess(t, limb.Kind, turn, 0);
                if (excess == 0 || double.IsNaN(excess)) continue;
                double bent = Js.Min(1, (turn.Bend - spec.From) / spec.From);
                double[] axis = V3.Normalize(V3.Sub(b, a));
                double[] lower = V3.Sub(c, b);
                LimbTurn probed = Joints.LimbTwist(t, axes, limb.Kind, limb.Side, a, b, V3.Add(b, Joints.TurnAbout(lower, axis, 0.05)));
                if (probed == null) continue;
                double back = -Js.Sign(excess) * Js.Or(Js.Sign(JsMath.Sin(probed.Twist - turn.Twist)), 1);
                CorrectJoint(t, fighter, limb.End, new double[0], V3.Sub(Joints.TurnAbout(lower, axis, back * Js.Min(spec.LimpHold, System.Math.Abs(excess)) * bent), lower));
            }
        }

        /// <summary>
        /// physics.js:7285 lockHead(fighter, trunkUp, leftward): a head locked to the trunk (a jousting helm bolted to the breastplate) is
        /// put back where the trunk carries it (pose.js lockedHead), the correction shared by head and upper trunk by their masses.
        /// </summary>
        private static void LockHead(Tables t, Fighter fighter, double[] trunkUp, double[] leftward)
        {
            double[] neck = SolverPending.Point(fighter.X, P.Neck);
            double[] forward = V3.Normalize(V3.Cross(trunkUp, leftward));
            double restLean = SolverPending.StyleStanceLean(t, fighter) ?? t.Config.World.HeadLock.RestLean;
            double[] delta = V3.Sub(Pose.LockedHead(fighter.Body, neck, trunkUp, forward, restLean), SolverPending.Point(fighter.X, P.Head));
            if (V3.Length(delta) < 1e-9) return;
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
        }

        /// <summary>physics.js:7305 coneLimit(world, fighter, joint, pivot, tip, axis, limit): the tip stays within `limit` radians of `axis` about the pivot.</summary>
        private static void ConeLimit(World world, Fighter fighter, string joint, int pivot, int tip, double[] axis, double limit)
        {
            if (joint != null && fighter.Broken.Contains(joint)) return;
            double[] origin = SolverPending.Point(fighter.X, pivot);
            double[] offset = V3.Sub(SolverPending.Point(fighter.X, tip), origin);
            double length = V3.Length(offset);
            if (length < 1e-9) return;
            double angle = JsMath.Acos(Js.Max(-1, Js.Min(1, V3.Dot(offset, axis) / length)));
            if (angle <= limit) return;
            if (joint != null && Strain(world, fighter, joint, angle - limit)) return;
            double[] sideways = V3.Normalize(V3.Sub(offset, V3.Scale(axis, V3.Dot(offset, axis))));
            double[] limited = V3.Add(V3.Scale(axis, JsMath.Cos(limit) * length), V3.Scale(sideways, JsMath.Sin(limit) * length));
            CorrectJoint(world.Tables, fighter, tip, new double[] { pivot }, V3.Sub(limited, offset));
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
        private static void FoldLimit(Tables t, Fighter fighter, int rootIndex, int endIndex, double minimum)
        {
            double[] offset = V3.Sub(SolverPending.Point(fighter.X, endIndex), SolverPending.Point(fighter.X, rootIndex));
            double distance = V3.Length(offset);
            if (distance >= minimum || distance < 1e-9) return;
            CorrectJoint(t, fighter, endIndex, new double[] { rootIndex }, V3.Scale(offset, (minimum - distance) / distance));
        }
    }
}
