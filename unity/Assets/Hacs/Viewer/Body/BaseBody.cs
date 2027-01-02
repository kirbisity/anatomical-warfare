using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// A man's skin as src/loftbody.js builds it for the body style 'base' (bodystyles.js DEFAULT_BODY_STYLE): the modelled human body
    /// (src/basebody.js; without its head, hands and feet) placed on his rings, joints and build, bound to the rig by the model's own bone-heat
    /// weights. <c>buildLoftBody(body, { ...baseLoftOptions(false), base: true })</c>'s skin, in the JS world's axes and in its vertex and
    /// triangle order; the clothes and armour fitted over it are another slice's, so no skin is hidden under them.
    /// <para>Ported: baseBindJoints (basebody.js :824), placeBaseBody (:956) with the family of builds (baseFamily :897), shoulderPlus
    /// (:1592, design 'D2') and neckToHead (:1354), loftbody.js addBaseSkin (:3384), the bone-heat weights (baseHeatWeights :3660, the armpit
    /// :3693), computeNormals and weldBaseNormals (:4886). Measuring the mesh against the reference (measureBaseBody) and the loft's rings are
    /// the JS's: baked (<see cref="BaseRig"/>) and recorded (<see cref="BaseRecord"/>).</para>
    /// <para>Left out: neckUnderHead (the neck's top run up under the photo head's jaw line: NECK_JOIN.photoHead false, G5's), the texture
    /// coordinates (skintex's maps are a later slice), the fat masses that slosh (fatslosh.js), and skinning by dual quaternions
    /// (render.js SKIN_DQ): the shader blends the bones' matrices linearly.</para>
    /// </summary>
    public static class BaseBody
    {
        // ---- BASE_BODY (basebody.js :31-195), the numbers placeBaseBody reads
        private const double SpanMargin = 0.05;
        private const int RatioSmooth = 8;
        private const double StretchFrom = 0.2, StretchTo = 0.85;
        private const double CapReach0 = 0.12, CapReach1 = 0.22;
        private const double JoinFrom = -0.25, JoinTo = 0.3;
        private const double HeadHold = 0.85;
        private const double HeadSize = 1.12, HeadLift = 0.13, HeadSmaller = 0.045, DrawFrom = 0.05, DrawTo = 0.4;
        private const double MaleGirth = 1.11, ArmFloorFrom = 0.17, ArmFloorTo = 0.16, FloorGrow = 0.5;
        private const int ShoulderSmooth = 8;
        private const double HoldFrom = 0.3, HoldTo = 0.55;
        // shoulderPlus.D2 and its female overrides
        private const double In = 0.035, Trap = 0.085, TrapKeep = 0.25, Deltoid = 0.35, Arm = 0.78, ArmFrom = -0.05, ArmTo = 0.2, Square = 0.8, Edge = 0.005, Pit = 0.018,
            NeckTuck = 0.5, Chest = 1, ChestRows = 0.03, NeckCut = 0.75, Slope = 0.012, SlopeNeck = 0.5, FloorBy = 0, DeltoidWaste = 0.7;
        private const double FemaleIn = 0.05, FemaleDeltoid = 0.15, FemaleArm = 0.72;
        private const double ChestFrom0 = 0.35, ChestFrom1 = 0.5, ChestTo0 = 0.72, ChestTo1 = 0.82;
        private const double DeltoidBy0 = 0.4, DeltoidBy1 = 2.4;
        private const double NeckBand0 = 0.2, NeckBand1 = 0.4, NeckMost0 = 0.6, NeckMost1 = 1.6;
        private const double NeckEase0 = -0.05, NeckEase1 = 0.15, NeckEase2 = 0.5, NeckEase3 = 0.7;
        // (the family's ease towards each open border: by the part's name's end)
        private static readonly double[][] FamilyEase = { null, new[] { 0.4, 0.6 }, null, new[] { 0.55, 0.85 }, null, new[] { 0.55, 0.85 }, null, new[] { 0.6, 0.88 }, null, new[] { 0.6, 0.88 } };
        // ---- LOFT (loftbody.js)
        private const double ArmpitSharpen = 2, ArmpitFrom0 = -0.02, ArmpitFrom1 = 0.06, ArmpitTo0 = 0.45, ArmpitTo1 = 0.6;
        private const double BellyFrom = 0.035, BellyScale = 0.9, BellyDrop = 2.2, BallCentre = 0.18, BallDropShare = 0.5, BallTall = 0.26, BallWide = 1.5;
        private const double JointSpan = 0.13;
        private const int NormalPasses = 1;

        // the part's joints (basebody.js BASE_BODY.axes), by body.js P
        private static readonly int[] AxisFrom = { P.Pelvis, P.Neck, P.LShoulder, P.LElbow, P.RShoulder, P.RElbow, P.LHip, P.LKnee, P.RHip, P.RKnee };
        private static readonly int[] AxisTo = { P.Neck, P.Head, P.LElbow, P.LHand, P.RElbow, P.RHand, P.LKnee, P.LFoot, P.RKnee, P.RFoot };
        // the bone each part's forward axis is read from (loftbody.js :5836, :6038, :6118); -1: (1, 0, 0)
        private static readonly int[] ForwardBone = { -1, -1, Rig.LUpperArm, Rig.LUpperArm, Rig.RUpperArm, Rig.RUpperArm, Rig.LThigh, Rig.LShin, Rig.RThigh, Rig.RShin };

        /// <summary>basebody.js baseBindJoints: the joints the skin is placed on (Skin), the loft and rig are built on (Loft), and the skin is bound to (Bind), by P.</summary>
        public sealed class BindJoints
        {
            public D3[] Loft = new D3[P.Count], Skin = new D3[P.Count], Bind = new D3[P.Count];
            public D3 GameHead, BoundNeck, BoundHead;
            /// <summary>Each forearm's `extra` (left, right) and each upper arm's `within`.</summary>
            public double[] Extra = new double[2], Within = new double[2];
        }

        private struct PartFrame
        {
            public D3 A, Axis, DepthAxis, WidthAxis;
            public double Length;
        }

        // ---- three small helpers in vec's names
        private static D3 Add(in D3 a, in D3 b) => D3.Add(a, b);
        private static D3 Sub(in D3 a, in D3 b) => D3.Sub(a, b);
        private static D3 Scale(in D3 a, double s) => D3.Scale(a, s);
        private static double Smooth(double a, double b, double x)
        {
            double u = Math.Min(1, Math.Max(0, (x - a) / (b - a)));
            return u * u * (3 - 2 * u);
        }

        /// <summary>The man's base skin. <paramref name="rig"/>: his sex's baked mesh.</summary>
        public static LoftMesh Build(BodyRecord body, BaseRig rig) => Build(body, rig, body.Face != null ? FaceData.Shared() : null, true);

        /// <summary>
        /// The man's base skin; <paramref name="face"/> the head model's data (the jaw line's rings): with it, and a man whose record has a FACE block, the
        /// neck is run up under the photo head's jaw line (NECK_JOIN.photoHead, the page's default: <paramref name="photoHead"/> false is the drawn head's).
        /// </summary>
        public static LoftMesh Build(BodyRecord body, BaseRig rig, FaceData face, bool photoHead)
            => BuildWith(body, body.Base ?? throw new InvalidOperationException("no base record"), rig, face, photoHead);

        /// <summary>
        /// A crowd man's base skin (slice G9a): <c>buildLoftBody(body, { lowDetail: true, base: true })</c>'s skin before the clothes are fitted, on the crowd mesh
        /// (<see cref="BaseRig.SharedCrowd"/>) and the man's crowd record (<see cref="BodyRecord.CrowdBase"/>): no family of builds, no rules, no neck girth, and
        /// the weights the loft gives a point by distance to the bones (the crowd mesh has no bone-heat weights), the trunk's from its abdomen's lists.
        /// </summary>
        public static LoftMesh BuildCrowd(BodyRecord body, BaseRig rig) => BuildCrowd(body, rig, body.Face != null ? FaceData.Shared() : null, true);

        /// <summary>As <see cref="BuildCrowd(BodyRecord, BaseRig)"/>, with the head model's data and whether the neck runs up under the photo head (see <see cref="Build(BodyRecord, BaseRig, FaceData, bool)"/>).</summary>
        public static LoftMesh BuildCrowd(BodyRecord body, BaseRig rig, FaceData face, bool photoHead)
        {
            if (!rig.Crowd) throw new ArgumentException("not the crowd's mesh", nameof(rig));
            return BuildWith(body, body.CrowdBase ?? throw new InvalidOperationException("no crowd base record"), rig, face, photoHead);
        }

        private static LoftMesh BuildWith(BodyRecord body, BaseRecord rec, BaseRig rig, FaceData face, bool photoHead)
        {
            float[] placed = Placed(body, rec, rig, face, photoHead, out BoneFrame[] frames, out BoneFrame[] bindFrames, out NeckJoin join, out D3[] skinJoints, out float[] open);
            float[] drawn = Shaped(body, rig, placed, open, join, skinJoints);
            int count = rig.Render;
            // addBaseSkin :3397-3426: the drawn points, then the triangles
            var positions = new float[count * 3];
            for (int i = 0; i < count; i++) Array.Copy(drawn, rig.RenderSource[i] * 3, positions, i * 3, 3);
            // (the points the weights are made from: as placed)
            float[] weightPositions = positions;
            if (drawn != placed)
            {
                weightPositions = new float[count * 3];
                for (int i = 0; i < count; i++) Array.Copy(placed, rig.RenderSource[i] * 3, weightPositions, i * 3, 3);
            }
            // loftbody.js :6213-6214 computeNormals, weldBaseNormals
            float[] normals = LoftBody.ComputeNormals(positions, rig.Triangles);
            WeldNormals(normals, rig);
            // loftbody.js :6221: the neck's top lit as the head's wall it meets, blended in by its share
            if (join?.Walls != null && join.Walls.Count > 0)
            {
                for (int index = 0; index < count; index++)
                {
                    if (!join.Walls.TryGetValue(rig.RenderSource[index], out NeckWall wall)) continue;
                    int at = index * 3;
                    double m0 = normals[at] * (1 - wall.Share) + wall.Normal.X * wall.Share;
                    double m1 = normals[at + 1] * (1 - wall.Share) + wall.Normal.Y * wall.Share;
                    double m2 = normals[at + 2] * (1 - wall.Share) + wall.Normal.Z * wall.Share;
                    double length = JsMath.Hypot(m0, m1, m2);
                    if (length == 0 || double.IsNaN(length)) length = 1;
                    normals[at] = (float)(m0 / length);
                    normals[at + 1] = (float)(m1 / length);
                    normals[at + 2] = (float)(m2 / length);
                }
            }
            var skinIndex = new int[count * 4];
            var skinWeight = new float[count * 4];
            if (rig.Crowd) CrowdWeights(rig, body, weightPositions, frames, skinIndex, skinWeight);
            else HeatWeights(rig, body, weightPositions, frames, skinIndex, skinWeight);
            var starts = new int[BaseRig.PartCount + 1];
            for (int p = 0; p < BaseRig.PartCount; p++) starts[p] = rig.Ranges[p * 2];
            starts[BaseRig.PartCount] = count;
            return new LoftMesh(count, positions, normals, rig.Triangles, skinIndex, skinWeight, bindFrames, starts);
        }

        /// <summary>The placed points of the rig's sources (placeBaseBody), the neck's top run up under the photo head where the man has one.</summary>
        private static float[] Placed(BodyRecord body, BaseRecord rec, BaseRig rig, FaceData face, bool photoHead, out BoneFrame[] frames, out BoneFrame[] bindFrames, out NeckJoin join)
            => Placed(body, rec, rig, face, photoHead, out frames, out bindFrames, out join, out _, out _);

        /// <summary>As above; <paramref name="open"/>: the points before the neck's top is run up under the head (the same array where no head is drawn or nothing is to be mended).</summary>
        private static float[] Placed(BodyRecord body, BaseRecord rec, BaseRig rig, FaceData face, bool photoHead, out BoneFrame[] frames, out BoneFrame[] bindFrames, out NeckJoin join, out D3[] skinJoints, out float[] open)
        {
            var rigBody = new Rig(body);
            D3[] bindPoints = Rig.BindPoints(body);
            // loftbody.js :4987-4996
            BindJoints joints = BindJointsOf(rig, bindPoints, body.HeightM, rec.Apart, rec.WristToFist);
            frames = new BoneFrame[Rig.BoneCount];
            rigBody.BoneFrames(joints.Loft, frames);
            bindFrames = new BoneFrame[Rig.BoneCount];
            rigBody.BoneFrames(joints.Bind, bindFrames);
            // loftbody.js :4996: the head as it is drawn at rest, for the neck's top to run up into (basebody.js neckUnderHead)
            join = photoHead && face != null && body.Face != null
                ? new NeckJoin { Data = face, Frame = bindFrames[Rig.Head], Morph = FaceMorph.Weights(body.Has(BodyRecord.Female), body.Face.Morph) }
                : null;
            skinJoints = joints.Skin;
            float[] placed = open = Place(rig, rec, body, joints, frames);
            if (join == null) return placed;
            if (Mended(body, rig)) open = (float[])placed.Clone();
            join.Walls = NeckUnderHead(rig, placed, join, body.HeightM);
            return placed;
        }

        /// <summary>
        /// (Unity's own) The placed points as they are drawn: mended by <see cref="BodyForm"/> (the shoulder's cap, the waist, the leg's line), in a copy; the
        /// points as placed themselves where nothing is mended (the switch off, the crowd's mesh, a man under a kit modelled on the old body). The bone
        /// weights are made from the points as placed, so a man moves as he did.
        /// </summary>
        private static float[] Shaped(BodyRecord body, BaseRig rig, float[] placed, float[] open, NeckJoin join, D3[] skinJoints)
        {
            if (!Mended(body, rig)) return placed;
            var shaped = (float[])open.Clone();
            BodyForm.Mend(shaped, rig, skinJoints, body, Neighbours(rig));
            // (the mended neck run up under the head by itself: its top meets the head's wall, whatever was mended below)
            if (join != null) join.Walls = NeckUnderHead(rig, shaped, join, body.HeightM, OverHem);
            return shaped;
        }

        /// <summary>How far the mended neck's top stands out over the hem of the head's skirt (head radii): <see cref="NeckUnderHead"/>.</summary>
        private const double OverHem = 0.045;

        private static bool Mended(BodyRecord body, BaseRig rig) => BodyForm.On && !body.KitShape && (rig.Crowd ? BodyForm.Crowd : rig.BuildCoords.Length > 0);

        /// <summary>
        /// The base skin as the lofted armour adds it (loftbody.js addBaseSkin :3393): the drawn points (float32, rig.Render of them, by
        /// RenderSource) with the neck's top run up under the photo head (as <see cref="Build(BodyRecord, BaseRig)"/>), and the neck's top's walls
        /// (`neckNormals`: by source, in the order neckUnderHead met them, each wall's share and normal; empty where no head is drawn).
        /// </summary>
        internal static float[] DrawnForLoft(BodyRecord body, BaseRig rig, out int[] neckSources, out double[] neckShares, out double[] neckNormals)
            => DrawnForLoft(body, rig, out neckSources, out neckShares, out neckNormals, out _);

        /// <summary>As above, and <paramref name="weightPoints"/>: the drawn points as placed, before <see cref="BodyForm"/> (the same array where nothing is mended), which the weights are made from.</summary>
        internal static float[] DrawnForLoft(BodyRecord body, BaseRig rig, out int[] neckSources, out double[] neckShares, out double[] neckNormals, out float[] weightPoints)
        {
            float[] asPlaced = Placed(body, body.Base ?? throw new InvalidOperationException("no base record"), rig, body.Face != null ? FaceData.Shared() : null, true, out _, out _, out NeckJoin join, out D3[] skinJoints, out float[] open);
            float[] placed = Shaped(body, rig, asPlaced, open, join, skinJoints);
            var drawn = new float[rig.Render * 3];
            for (int i = 0; i < rig.Render; i++) Array.Copy(placed, rig.RenderSource[i] * 3, drawn, i * 3, 3);
            weightPoints = drawn;
            if (placed != asPlaced)
            {
                weightPoints = new float[rig.Render * 3];
                for (int i = 0; i < rig.Render; i++) Array.Copy(asPlaced, rig.RenderSource[i] * 3, weightPoints, i * 3, 3);
            }
            int n = join?.Walls?.Count ?? 0;
            neckSources = new int[n];
            neckShares = new double[n];
            neckNormals = new double[n * 3];
            int at = 0;
            if (n > 0)
                foreach (KeyValuePair<int, NeckWall> wall in join.Walls)
                {
                    neckSources[at] = wall.Key;
                    neckShares[at] = wall.Value.Share;
                    neckNormals[at * 3] = wall.Value.Normal.X; neckNormals[at * 3 + 1] = wall.Value.Normal.Y; neckNormals[at * 3 + 2] = wall.Value.Normal.Z;
                    at++;
                }
            return drawn;
        }

        // ================================================================================================================ baseBindJoints

        /// <summary>basebody.js baseBindJoints (:824-882).</summary>
        public static BindJoints BindJointsOf(BaseRig rig, D3[] joints, double height, double apart, double wristToFist)
        {
            var moved = new D3[P.Count];
            for (int j = 0; j < P.Count; j++) moved[j] = Add(rig.MeshJoints[j], Sub(joints[j], rig.RefJoints[j]));
            var loft = new D3[P.Count];
            Array.Copy(moved, loft, P.Count);
            void Chain(int a, int b, int c)
            {
                loft[b] = Add(loft[a], Scale(D3.Normalize(Sub(moved[b], moved[a])), D3.Length(Sub(joints[b], joints[a]))));
                if (c >= 0) loft[c] = Add(loft[b], Scale(D3.Normalize(Sub(moved[c], moved[b])), D3.Length(Sub(joints[c], joints[b]))));
            }
            int[] shoulders = { P.LShoulder, P.RShoulder }, hips = { P.LHip, P.RHip };
            int[] elbows = { P.LElbow, P.RElbow }, hands = { P.LHand, P.RHand }, knees = { P.LKnee, P.RKnee }, feet = { P.LFoot, P.RFoot };
            for (int s = 0; s < 2; s++)
            {
                loft[shoulders[s]] = new D3(moved[shoulders[s]].X, moved[shoulders[s]].Y, joints[shoulders[s]].Z * apart);
                loft[hips[s]] = new D3(moved[hips[s]].X, moved[hips[s]].Y, moved[hips[s]].Z * apart);
            }
            Chain(P.Neck, P.Head, -1);
            for (int s = 0; s < 2; s++)
            {
                Chain(shoulders[s], elbows[s], hands[s]);
                Chain(hips[s], knees[s], feet[s]);
            }
            var result = new BindJoints();
            Array.Copy(loft, result.Skin, P.Count);
            loft[P.Head] = Add(loft[P.Neck], Sub(joints[P.Head], joints[P.Neck]));
            result.GameHead = loft[P.Head];
            for (int s = 0; s < 2; s++)
            {
                D3 elbow = loft[elbows[s]], hand = loft[hands[s]];
                D3 along = D3.Normalize(Sub(hand, elbow));
                double modelled = D3.Length(Sub(moved[hands[s]], moved[elbows[s]]));
                result.Skin[hands[s]] = Add(elbow, Scale(along, modelled));
                result.Extra[s] = Math.Max(0, D3.Length(Sub(hand, elbow)) - wristToFist - modelled);
                double upper = D3.Length(Sub(loft[elbows[s]], loft[shoulders[s]]));
                result.Within[s] = Math.Max(0, upper - D3.Length(Sub(moved[elbows[s]], moved[shoulders[s]])));
            }
            Array.Copy(loft, result.Loft, P.Count);
            Array.Copy(loft, result.Bind, P.Count);
            // each chain carried onto the rig's root: roots pelvis, neck (+ head), each shoulder (+ elbow, hand), each hip (+ knee, foot)
            void Carry(int root, int a, int b)
            {
                D3 shift = Sub(joints[root], loft[root]);
                result.Bind[root] = Add(loft[root], shift);
                if (a >= 0) result.Bind[a] = Add(loft[a], shift);
                if (b >= 0) result.Bind[b] = Add(loft[b], shift);
            }
            Carry(P.Pelvis, -1, -1);
            Carry(P.Neck, P.Head, -1);
            for (int s = 0; s < 2; s++)
            {
                Carry(shoulders[s], elbows[s], hands[s]);
                Carry(hips[s], knees[s], feet[s]);
            }
            result.BoundNeck = result.Bind[P.Neck];
            result.BoundHead = result.Bind[P.Head];
            return result;
        }

        // ================================================================================================================ placeBaseBody

        private static PartFrame FrameOf(in D3 a, in D3 b, in D3 forward)
        {
            D3 along = Sub(b, a);
            double length = D3.Length(along);
            D3 axis = Scale(along, 1 / length);
            D3 depth = D3.Normalize(Sub(forward, Scale(axis, D3.Dot(forward, axis))));
            return new PartFrame { A = a, Axis = axis, Length = length, DepthAxis = depth, WidthAxis = D3.Cross(axis, depth) };
        }

        /// <summary>basebody.js axisCoords: a point's place on a part's own axis line: t along, out fore and aft, out across.</summary>
        private static void AxisCoords(in PartFrame f, in D3 point, out double t, out double x, out double y)
        {
            D3 rel = Sub(point, f.A);
            t = D3.Dot(rel, f.Axis) / f.Length;
            D3 outward = Sub(rel, Scale(f.Axis, t * f.Length));
            x = D3.Dot(outward, f.DepthAxis);
            y = D3.Dot(outward, f.WidthAxis);
        }

        private static D3 At(float[] a, int v) => new D3(a[v * 3], a[v * 3 + 1], a[v * 3 + 2]);

        /// <summary>The placed points of <paramref name="rig"/>'s sources (basebody.js placeBaseBody's `placed`, float32 as the JS's Float32Array).</summary>
        private static float[] Place(BaseRig rig, BaseRecord rec, BodyRecord body, BindJoints bind, BoneFrame[] boneFrames)
        {
            double height = body.HeightM;
            D3[] joints = bind.Skin;
            int n = rig.Sources;
            var frames = new PartFrame[BaseRig.PartCount];
            for (int p = 0; p < BaseRig.PartCount; p++)
            {
                D3 forward = ForwardBone[p] < 0 ? D3.UnitX : boneFrames[ForwardBone[p]].X;
                frames[p] = FrameOf(joints[AxisFrom[p]], joints[AxisTo[p]], forward);
            }
            double herShare = Math.Min(1, Math.Max(0, rec.Family[0]));
            const int count = BaseRig.Stops;

            // ---- the ratios: this body's rings over the reference's, smoothed along each part
            var smooth = new double[BaseRig.PartCount][];
            for (int p = 0; p < BaseRig.PartCount; p++)
            {
                var raw = new double[(count + 1) * 3];
                for (int i = 0; i <= count; i++)
                {
                    int at = (p * (count + 1) + i) * 3;
                    double d0 = rig.RefRows[at], w0 = rig.RefRows[at + 1], o0 = rig.RefRows[at + 2];
                    raw[i * 3] = rec.Rings[at] / (d0 == 0 ? 1e-6 : d0);
                    raw[i * 3 + 1] = rec.Rings[at + 1] / (w0 == 0 ? 1e-6 : w0);
                    raw[i * 3 + 2] = rec.Rings[at + 2] - o0;
                }
                smooth[p] = new double[(count + 1) * 3];
                for (int i = 0; i <= count; i++)
                {
                    double s0 = 0, s1 = 0, s2 = 0, weight = 0;
                    for (int k = -RatioSmooth; k <= RatioSmooth; k++)
                    {
                        int row = Math.Min(count, Math.Max(0, i + k)) * 3;
                        s0 += raw[row]; s1 += raw[row + 1]; s2 += raw[row + 2];
                        weight += 1;
                    }
                    smooth[p][i * 3] = s0 / weight; smooth[p][i * 3 + 1] = s1 / weight; smooth[p][i * 3 + 2] = s2 / weight;
                }
            }
            void Own(int p, double t, out double kx, out double ky, out double lean)
            {
                double from = rig.Spans[p * 2], to = rig.Spans[p * 2 + 1];
                double span = to - from;
                double at = Math.Min(count, Math.Max(0, (t - from) / (span == 0 ? 1 : span) * count));
                int index = Math.Min(count - 1, (int)Math.Floor(at));
                double f = at - index;
                double[] s = smooth[p];
                kx = s[index * 3] + (s[(index + 1) * 3] - s[index * 3]) * f;
                ky = s[index * 3 + 1] + (s[(index + 1) * 3 + 1] - s[index * 3 + 1]) * f;
                lean = s[index * 3 + 2] + (s[(index + 1) * 3 + 2] - s[index * 3 + 2]) * f;
            }
            // across each joint the ratio eases from the parent's into the part's own (BASE_BODY.joins, joinRatio)
            var joined = new bool[BaseRig.PartCount];
            var joint = new double[BaseRig.PartCount];
            void Join(int child, int parent, double at)
            {
                Own(parent, at, out double kx, out double ky, out _);
                double ownMean = 0;
                bool upper = child == BaseRig.LUpper || child == BaseRig.RUpper;
                if (upper) { Own(child, 0, out double ax, out double ay, out _); ownMean = (ax + ay) / 2; }
                joint[child] = (kx + ky) / 2 + (upper ? ((ownMean - (kx + ky) / 2) * Math.Min(1, rec.ShoulderKeep)) : 0);
                joined[child] = true;
            }
            Join(BaseRig.LUpper, BaseRig.Trunk, 0.91); Join(BaseRig.RUpper, BaseRig.Trunk, 0.91);
            Join(BaseRig.LFore, BaseRig.LUpper, 1); Join(BaseRig.RFore, BaseRig.RUpper, 1);
            Join(BaseRig.LThigh, BaseRig.Trunk, 0); Join(BaseRig.RThigh, BaseRig.Trunk, 0);
            Join(BaseRig.LShin, BaseRig.LThigh, 1); Join(BaseRig.RShin, BaseRig.RThigh, 1);
            Join(BaseRig.Neck, BaseRig.Trunk, 1);
            void Ratio(int p, double t, out double kx, out double ky, out double lean)
            {
                Own(p, t, out double mx, out double my, out double ml);
                if (!joined[p]) { kx = mx; ky = my; lean = ml; return; }
                double u = Math.Min(1, Math.Max(0, (t - JoinFrom) / (JoinTo - JoinFrom)));
                double w = u * u * (3 - 2 * u);
                kx = joint[p] + (mx - joint[p]) * w;
                ky = joint[p] + (my - joint[p]) * w;
                lean = ml * w;
            }
            void RefRing(int p, double t, out double depth, out double width)
            {
                double from = rig.Spans[p * 2], to = rig.Spans[p * 2 + 1];
                double span = to - from;
                double at = Math.Min(count, Math.Max(0, (t - from) / (span == 0 ? 1 : span) * count));
                int index = Math.Min(count - 1, (int)Math.Floor(at));
                double f = at - index;
                depth = rig.RefDepth(p, index) + (rig.RefDepth(p, index + 1) - rig.RefDepth(p, index)) * f;
                width = rig.RefWidth(p, index) + (rig.RefWidth(p, index + 1) - rig.RefWidth(p, index)) * f;
            }

            // the belly's dome (loftbody.js baseBelly), on the trunk
            double fatLayer = Math.Max(0, body.SkinRadius(BodyRecord.TrunkSegment) - body.MuscleRadius(BodyRecord.TrunkSegment));
            double belly = Math.Max(0, fatLayer - BellyFrom);
            double bellyDepth = 0, bellyDrop = 0, bellyCentre = 0;
            if (belly > 0)
            {
                bellyDepth = belly * BellyScale;
                bellyDrop = belly * BellyDrop;
                double trunkLength = D3.Length(Sub(bind.Loft[P.Neck], bind.Loft[P.Pelvis]));
                bellyCentre = BallCentre - (bellyDrop / trunkLength) * BallDropShare;
            }

            double Hump(double x, double centre, double width) => JsMath.Pow(Math.Max(0, 1 - JsMath.Pow((x - centre) / width, 2)), 2);
            double Muscle(int p, double t, double angle)
            {
                bool upper = p == BaseRig.LUpper || p == BaseRig.RUpper, fore = p == BaseRig.LFore || p == BaseRig.RFore;
                if (!upper && !fore) return 0;
                double outerSign = p == BaseRig.LUpper || p == BaseRig.LFore ? 1 : -1;
                double fa = Math.Abs(angle);
                double outer = JsMath.Sin(angle) * outerSign;
                double m = upper ? rec.ArmForms[0] : rec.ArmForms[2];
                double j = upper ? rec.ArmForms[1] : rec.ArmForms[3];
                if (upper)
                {
                    double deltoid = 0.8 * Hump(t, 0.12, 0.2) * (0.4 + 0.6 * Smooth(-0.3, 0.6, outer));
                    double tuck = -0.4 * Hump(t, 0.42 - 0.12 * Math.Abs(JsMath.Cos(angle)), 0.06) * Smooth(-0.6, 0.2, outer);
                    double biceps = 0.7 * Hump(fa, 0, 0.9) * Hump(t, 0.6, 0.25);
                    double triceps = 0.6 * Hump(Math.PI - fa, 0, 1.0) * Hump(t, 0.48, 0.28);
                    double groove = -0.3 * Hump(fa, Math.PI / 2, 0.3) * Smooth(0.3, 0.4, t) * (1 - Smooth(0.8, 0.9, t));
                    double point = 0.4 * Hump(t, 0.95, JointSpan) * Hump(Math.PI - fa, 0, 0.8);
                    double crease = -Hump(t, 0.97, 0.6 * JointSpan) * Hump(fa, 0, 0.7);
                    return m * (deltoid + tuck + biceps + triceps + groove) + j * (point + crease);
                }
                double swell = 0.6 * Hump(t, 0.22, 0.2) * (Hump(angle * outerSign, 0.7, 0.9) + 0.7 * Hump(angle * outerSign, -0.8, 0.9));
                double elbow = 1.3 * Hump(t, 0, JointSpan) * Hump(Math.PI - fa, 0, 0.8);
                double wrist = -0.8 * Smooth(0.65, 0.95, t);
                return m * swell + j * (elbow + wrist);
            }

            // an arm's length against the model's (alongOf)
            double AlongOf(int p, double t, double along)
            {
                bool fore = p == BaseRig.LFore || p == BaseRig.RFore, upper = p == BaseRig.LUpper || p == BaseRig.RUpper;
                if (!fore && !upper) return along;
                int side = p == BaseRig.LFore || p == BaseRig.LUpper ? 0 : 1;
                double extraRaw = fore ? bind.Extra[side] : 0;
                double within = upper ? bind.Within[side] : 0;
                double end = extraRaw != 0 ? rig.Spans[p * 2 + 1] - SpanMargin : 1;
                double extra = extraRaw != 0 ? extraRaw + (1 - end) * frames[p].Length : 0;
                double u = t / end;
                double x = Math.Min(1, Math.Max(0, (u - StretchFrom) / (StretchTo - StretchFrom)));
                double shaft = x - JsMath.Sin(2 * Math.PI * x) / (2 * Math.PI);
                return along + (extra * shaft + within * (shaft - Math.Min(1, Math.Max(0, u))));
            }

            D3 PlaceOne(int p, int k, double starved, int vertex, int facingAt)
            {
                PartFrame frame = frames[p];
                float[] c = rig.Coords;
                double share = rec.Relief[p];
                // (doubles: the JS reads its Float32Array's values as numbers)
                double t = (double)c[k + 3] + ((double)c[k] - c[k + 3]) * share;
                double x = (double)c[k + 4] + ((double)c[k + 1] - c[k + 4]) * share;
                double y = (double)c[k + 5] + ((double)c[k + 2] - c[k + 5]) * share;
                Ratio(p, t, out double kx, out double ky, out double lean);
                if (p == BaseRig.Trunk && rec.ShoulderKeep > 0)
                {
                    D3 point = Add(Add(frame.A, Scale(frame.Axis, t * frame.Length)), Add(Scale(frame.DepthAxis, x), Scale(frame.WidthAxis, y)));
                    for (int side = 0; side < 2; side++)
                    {
                        int arm = side == 0 ? BaseRig.LUpper : BaseRig.RUpper;
                        double off = D3.Length(Sub(point, joints[side == 0 ? P.LShoulder : P.RShoulder]));
                        double r0 = CapReach0 * height / 1.8, r1 = CapReach1 * height / 1.8;
                        double w = (1 - Math.Min(1, Math.Max(0, (off - r0) / (r1 - r0)))) * Math.Min(1, rec.ShoulderKeep);
                        if (w > 0)
                        {
                            Own(arm, 0.35, out double ax, out double ay, out _);
                            double armRatio = (ax + ay) / 2;
                            kx += (armRatio - kx) * w;
                            ky += (armRatio - ky) * w;
                        }
                    }
                }
                RefRing(p, t, out double refDepth, out double refWidth);
                double dx = (kx - 1) * (kx < 1 ? x : Math.Max(-refDepth, Math.Min(refDepth, x)));
                double dy = (ky - 1) * (ky < 1 ? y : Math.Max(-refWidth, Math.Min(refWidth, y)));
                double n0 = rig.Facing[facingAt], n1 = rig.Facing[facingAt + 1], n2 = rig.Facing[facingAt + 2];
                const double normalShare = 1;
                double dn = dx * n1 + dy * n2;
                double px = x + dx + (n1 * dn - dx) * normalShare + lean;
                double py = y + dy + (n2 * dn - dy) * normalShare;
                double lift = n0 * dn * normalShare;
                double swell = 0, hang = 0;
                double angle0 = JsMath.Atan2(y, x);
                if (p == BaseRig.Trunk && belly > 0)
                {
                    double round = JsMath.Atan2(JsMath.Sin(angle0), JsMath.Cos(angle0));
                    double r2 = JsMath.Pow((t - bellyCentre) / BallTall, 2) + JsMath.Pow(round / BallWide, 2);
                    if (r2 < 1)
                    {
                        double dome = JsMath.Pow(1 - r2, 2);
                        double below = Math.Min(1, Math.Max(0, (bellyCentre - t) / BallTall));
                        swell = bellyDepth * dome;
                        hang = bellyDrop * dome * below * below * (3 - 2 * below);
                    }
                }
                double length = JsMath.Hypot(px, py);
                if (length == 0 || double.IsNaN(length)) length = 1e-9;
                double add = starved + swell + Muscle(p, t, angle0);
                px += (px / length) * add;
                py += (py / length) * add;
                double along = AlongOf(p, t, t * frame.Length - hang + lift);
                return new D3(
                    frame.A.X + frame.Axis.X * along + frame.DepthAxis.X * px + frame.WidthAxis.X * py,
                    frame.A.Y + frame.Axis.Y * along + frame.DepthAxis.Y * px + frame.WidthAxis.Y * py,
                    frame.A.Z + frame.Axis.Z * along + frame.DepthAxis.Z * px + frame.WidthAxis.Z * py);
            }

            var placed = new float[n * 3];
            for (int vertex = 0; vertex < n; vertex++)
            {
                int k = vertex * 12;
                double starved = rig.Starved[vertex] * height * rec.Starve;
                int part = rig.Part[vertex], part2 = rig.Part2[vertex];
                D3 one = PlaceOne(part, k, starved, vertex, vertex * 6);
                double blend = rig.Blend[vertex];
                if (blend > 0 && part2 != part)
                {
                    D3 other = PlaceOne(part2, k + 6, starved, vertex, vertex * 6 + 3);
                    one = new D3(one.X + (other.X - one.X) * blend, one.Y + (other.Y - one.Y) * blend, one.Z + (other.Z - one.Z) * blend);
                }
                placed[vertex * 3] = (float)one.X; placed[vertex * 3 + 1] = (float)one.Y; placed[vertex * 3 + 2] = (float)one.Z;
            }

            // ---- the neighbours (through the drawn triangles, as shoulderPlus reads them: JS Sets' insertion order)
            List<int>[] neighbours = Neighbours(rig);
            ShoulderPlus(rig, rec, joints, bind, frames, placed, neighbours, height, rec.Waste * (1 - herShare), rec.NeckGirth);
            // (basebody.js :1146 `if (family && sources.builds)`: the crowd's mesh has no builds, and a family of all zeros would put every point on its axis's start)
            if (rig.BuildCoords.Length > 0) Family(rig, rec, frames, placed, height, AlongOf, bind.GameHead, rec.Across);
            if (NeckSlim && rig.BuildCoords.Length > 0) SlimNeck(rig, placed, frames[BaseRig.Neck], height, rec.NeckGirth, rig.Female);
            NeckToHead(rig, placed, bind.BoundHead, bind.BoundNeck, frames[BaseRig.Neck], height, bind.GameHead);
            return placed;
        }

        private static List<int>[] Neighbours(BaseRig rig)
        {
            var lists = new List<int>[rig.Sources];
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<int>(8);
            int[] tri = rig.Triangles;
            for (int corner = 0; corner < tri.Length; corner += 3)
            {
                int a = rig.RenderSource[tri[corner]], b = rig.RenderSource[tri[corner + 1]], c = rig.RenderSource[tri[corner + 2]];
                AddOnce(lists[a], b); AddOnce(lists[a], c);
                AddOnce(lists[b], a); AddOnce(lists[b], c);
                AddOnce(lists[c], a); AddOnce(lists[c], b);
            }
            return lists;
        }

        private static void AddOnce(List<int> list, int value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == value) return;
            list.Add(value);
        }

        /// <summary>basebody.js laplacian: `passes` rounds of each point halfway to its neighbours' mean, in float32.</summary>
        private static float[] Laplacian(float[] positions, List<int>[] neighbours, int passes)
        {
            float[] current = (float[])positions.Clone();
            for (int pass = 0; pass < passes; pass++)
            {
                float[] next = (float[])current.Clone();
                for (int vertex = 0; vertex < neighbours.Length; vertex++)
                {
                    List<int> list = neighbours[vertex];
                    if (list.Count == 0) continue;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        double sum = 0;
                        for (int k = 0; k < list.Count; k++) sum += current[list[k] * 3 + axis];
                        next[vertex * 3 + axis] = (float)(0.5 * current[vertex * 3 + axis] + 0.5 * (sum / list.Count));
                    }
                }
                current = next;
            }
            return current;
        }

        // ================================================================================================================ baseFamily

        /// <summary>basebody.js baseFamily (:897-944): the points put where the blend of the family's builds has them, on this man's skeleton.</summary>
        private static void Family(BaseRig rig, BaseRecord rec, PartFrame[] frames, float[] placed, double height, Func<int, double, double, double> along, D3 head, double across)
        {
            double size = height / rig.Height;
            var used = new List<int>();
            for (int b = 0; b < BaseRig.Builds; b++) if (rec.Family[b] != 0) used.Add(b);
            var c = new double[6];
            D3 At6(int p, int k)
            {
                PartFrame frame = frames[p];
                double deep = p == BaseRig.Neck ? 1 : p == BaseRig.Trunk ? 1 : across;
                double wide = p == BaseRig.Neck ? 1 : across;
                double distance = along(p, c[k], c[k] * frame.Length);
                return new D3(
                    frame.A.X + frame.Axis.X * distance + (frame.DepthAxis.X * c[k + 1] * deep + frame.WidthAxis.X * c[k + 2] * wide) * size,
                    frame.A.Y + frame.Axis.Y * distance + (frame.DepthAxis.Y * c[k + 1] * deep + frame.WidthAxis.Y * c[k + 2] * wide) * size,
                    frame.A.Z + frame.Axis.Z * distance + (frame.DepthAxis.Z * c[k + 1] * deep + frame.WidthAxis.Z * c[k + 2] * wide) * size);
            }
            for (int vertex = 0; vertex < rig.Sources; vertex++)
            {
                int part = rig.Part[vertex];
                double[] ease = FamilyEase[part];
                double share = 1;
                if (ease != null)
                {
                    double u = Math.Min(1, Math.Max(0, (rig.Coords[vertex * 12] - ease[0]) / (ease[1] - ease[0])));
                    share = 1 - u * u * (3 - 2 * u);
                    if (share <= 0) continue;
                }
                for (int k = 0; k < 6; k++) c[k] = 0;
                for (int u = 0; u < used.Count; u++)
                {
                    int build = used[u];
                    double weight = rec.Family[build];
                    for (int k = 0; k < 6; k++) c[k] += weight * rig.BuildCoords[build][vertex * 6 + k];
                }
                D3 one = At6(part, 0);
                double blend = rig.Blend[vertex];
                int part2 = rig.Part2[vertex];
                if (blend > 0 && part2 != part)
                {
                    D3 other = At6(part2, 3);
                    one = new D3(one.X + (other.X - one.X) * blend, one.Y + (other.Y - one.Y) * blend, one.Z + (other.Z - one.Z) * blend);
                }
                if (part == BaseRig.Neck || part == BaseRig.Trunk)
                {
                    AxisCoords(frames[BaseRig.Neck], one, out double t, out double x, out double y);
                    if (t > HoldFrom)
                    {
                        D3 move = HeadHolds(one, head, height, t, x, y, HoldFrom, HoldTo);
                        one = new D3(one.X + move.X, one.Y + move.Y, one.Z + move.Z);
                    }
                }
                if (share < 1)
                {
                    double px = placed[vertex * 3], py = placed[vertex * 3 + 1], pz = placed[vertex * 3 + 2];
                    one = new D3(px + (one.X - px) * share, py + (one.Y - py) * share, pz + (one.Z - pz) * share);
                }
                placed[vertex * 3] = (float)one.X; placed[vertex * 3 + 1] = (float)one.Y; placed[vertex * 3 + 2] = (float)one.Z;
            }
        }

        // ================================================================================================================ SlimNeck (Unity's own, off by default)

        /// <summary>
        /// PROTOTYPE, off by default (unity/Docs~/lead/needs/mac-neck.md): the neck and the trapezius' climb up it drawn to the man's own neck girth.
        /// On a family body the family's builds place the neck and the trunk after shoulderPlus has drawn the neck to <c>neckGirth</c> and lowered
        /// the trapezius, so neither shows: every man's neck is the builds' blend, and a light trained man takes up to 1.3 of the muscular build
        /// (the base model) and its neck. On, the neck's middle is drawn in to the girth (never out), and its base, over the trapezius, to
        /// ANSUR II's base-over-middle ratio of the middle as drawn. Off, the body is the JS's bit for bit (basebody.json, the fit goldens and the
        /// parity looks hold). Only the drawn skin moves; the sim's radii are untouched. On for a run started with <c>-neckSlim</c> on the command
        /// line (the before-and-after sheets: UnitSheets ... -neckSlim; read from the command line so a domain reload keeps it).
        /// </summary>
        public static bool NeckSlim = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-neckSlim") >= 0;

        // the neck's middle and base measured (t of the neck), the least scale, ANSUR II's neck base over neck girth (men 1.11, women 1.14, BMI under 25),
        // the scale's ease along the neck (t) and out from its axis (in radii of the middle)
        private const double SlimMid0 = 0.38, SlimMid1 = 0.52, SlimBase0 = 0.22, SlimBase1 = 0.36, SlimLeast = 0.75, SlimBaseMale = 1.12, SlimBaseFemale = 1.14;
        private const double SlimFrom0 = -0.3, SlimFrom1 = 0.05, SlimTo0 = 0.6, SlimTo1 = 0.75, SlimBlend0 = 0.3, SlimBlend1 = 0.45, SlimReach0 = 1.4, SlimReach1 = 2.6;

        private static void SlimNeck(BaseRig rig, float[] placed, in PartFrame neck, double height, double neckGirth, bool female)
        {
            if (neckGirth <= 0) return;
            double reach = 0.09 * height / 1.8;
            PartFrame frame = neck;
            double Ring(double t0, double t1, out double cx, out double cy)
            {
                var xs = new List<double>();
                var ys = new List<double>();
                for (int v = 0; v < rig.Sources; v++)
                {
                    if (rig.Part[v] != BaseRig.Neck && rig.Part[v] != BaseRig.Trunk) continue;
                    AxisCoords(frame, At(placed, v), out double t, out double x, out double y);
                    if (t > t0 && t < t1 && JsMath.Hypot(x, y) < reach) { xs.Add(x); ys.Add(y); }
                }
                cx = 0; cy = 0;
                if (xs.Count < 8) return 0;
                for (int i = 0; i < xs.Count; i++) { cx += xs[i]; cy += ys[i]; }
                cx /= xs.Count; cy /= xs.Count;
                var bx = new double[24];
                var by = new double[24];
                var br = new double[24];
                var has = new bool[24];
                for (int i = 0; i < xs.Count; i++)
                {
                    int k = (int)Math.Floor((Math.Atan2(ys[i] - cy, xs[i] - cx) + Math.PI) / (2 * Math.PI) * 24) % 24;
                    double r = Math.Sqrt((xs[i] - cx) * (xs[i] - cx) + (ys[i] - cy) * (ys[i] - cy));
                    if (!has[k] || r > br[k]) { has[k] = true; bx[k] = xs[i]; by[k] = ys[i]; br[k] = r; }
                }
                var rx = new List<double>();
                var ry = new List<double>();
                for (int k = 0; k < 24; k++) if (has[k]) { rx.Add(bx[k]); ry.Add(by[k]); }
                double length = 0;
                for (int i = 0; i < rx.Count; i++)
                {
                    int j = (i + 1) % rx.Count;
                    length += Math.Sqrt((rx[j] - rx[i]) * (rx[j] - rx[i]) + (ry[j] - ry[i]) * (ry[j] - ry[i]));
                }
                return length;
            }
            double mid = Ring(SlimMid0, SlimMid1, out double ccx, out double ccy);
            double baseRing = Ring(SlimBase0, SlimBase1, out _, out _);
            if (mid <= 0 || baseRing <= 0) return;
            double kMid = Math.Min(1, Math.Max(SlimLeast, neckGirth / mid));
            double kBase = Math.Min(1, Math.Max(SlimLeast, mid * kMid * (female ? SlimBaseFemale : SlimBaseMale) / baseRing));
            double r0 = mid / (2 * Math.PI);
            for (int v = 0; v < rig.Sources; v++)
            {
                if (rig.Part[v] != BaseRig.Neck && rig.Part[v] != BaseRig.Trunk) continue;
                AxisCoords(frame, At(placed, v), out double t, out double x, out double y);
                double dx = x - ccx, dy = y - ccy;
                double w = Smooth(SlimFrom0, SlimFrom1, t) * (1 - Smooth(SlimTo0, SlimTo1, t)) * (1 - Smooth(SlimReach0 * r0, SlimReach1 * r0, Math.Sqrt(dx * dx + dy * dy)));
                if (w <= 0) continue;
                double k = kBase + (kMid - kBase) * Smooth(SlimBlend0, SlimBlend1, t);
                double s = (k - 1) * w;
                placed[v * 3] = (float)(placed[v * 3] + (frame.DepthAxis.X * dx + frame.WidthAxis.X * dy) * s);
                placed[v * 3 + 1] = (float)(placed[v * 3 + 1] + (frame.DepthAxis.Y * dx + frame.WidthAxis.Y * dy) * s);
                placed[v * 3 + 2] = (float)(placed[v * 3 + 2] + (frame.DepthAxis.Z * dx + frame.WidthAxis.Z * dy) * s);
            }
        }

        /// <summary>basebody.js headHold: the move that brings a point within the head's radius of its centre (none below `from`, all from `to`).</summary>
        private static D3 HeadHolds(in D3 point, in D3 head, double height, double t, double x, double y, double from = 0.3, double to = 0.7)
        {
            D3 off = Sub(point, head);
            double reach = D3.Length(off);
            double radius = 0.055 * height * (1 - HeadSmaller);
            double hold = HeadHold * radius;
            if (reach <= hold) return D3.Zero;
            double r0 = JsMath.Hypot(x, y);
            if (r0 == 0 || double.IsNaN(r0)) r0 = 1;
            double behind = Math.Max(1 - Smooth(-0.2, 0.3, x / r0), Smooth(0.35, 0.7, Math.Abs(y) / r0));
            double under = 1 - Smooth(radius, 1.5 * radius, r0);
            return Scale(off, -((reach - hold) / reach) * behind * under * Smooth(from, to, t));
        }

        /// <summary>basebody.js neckToHead (:1354): the neck's top taken up to the head as it is drawn.</summary>
        private static void NeckToHead(BaseRig rig, float[] placed, in D3 head, in D3 neck, in PartFrame frame, double height, in D3 held)
        {
            double radius = 0.055 * height;
            D3 upright = D3.Normalize(Sub(head, neck));
            D3 ahead = Sub(head, held);
            D3 raise = Add(Scale(upright, (HeadLift + 0.5 * HeadSize * HeadSmaller) * radius), Sub(ahead, Scale(upright, D3.Dot(ahead, upright))));
            for (int vertex = 0; vertex < rig.Sources; vertex++)
            {
                int part = rig.Part[vertex];
                if (part != BaseRig.Neck && part != BaseRig.Trunk) continue;
                AxisCoords(frame, At(placed, vertex), out double t, out double x, out double y);
                if (t <= DrawFrom) continue;
                double up = Smooth(DrawFrom, DrawTo, t) * (1 - Smooth(radius, 1.6 * radius, JsMath.Hypot(x, y)));
                placed[vertex * 3] = (float)(placed[vertex * 3] + raise.X * up);
                placed[vertex * 3 + 1] = (float)(placed[vertex * 3 + 1] + raise.Y * up);
                placed[vertex * 3 + 2] = (float)(placed[vertex * 3 + 2] + raise.Z * up);
            }
        }

        // ================================================================================================================ neckUnderHead (G5a)

        /// <summary>What neckUnderHead is given (loftbody.js :4996 `drawnHead`): the head bone's frame at rest and the body's morph, and the head model's data; and what it returns: the walls.</summary>
        private sealed class NeckJoin
        {
            public FaceData Data;
            public BoneFrame Frame;
            public MorphWeights Morph;
            public Dictionary<int, NeckWall> Walls;
        }

        /// <summary>A neck point's normal near the jaw line, the head's wall's there, and its share (basebody.js neckUnderHead's `normals`).</summary>
        private struct NeckWall
        {
            public D3 Normal;
            public double Share;
        }

        /// <summary>
        /// basebody.js neckUnderHead (:1469-1568): the neck's top (and the trunk's points that climb it) run up into the head over its jaw line
        /// (BASE_BODY.neckUnder), on the placed points (changed in place), round the head's upright axis. Returns each changed point's wall normal.
        /// </summary>
        private static Dictionary<int, NeckWall> NeckUnderHead(BaseRig rig, float[] placed, NeckJoin join, double height, double overHem = 0)
        {
            const double Seat = 0.18;
            BoneFrame frame = join.Frame;
            var normals = new Dictionary<int, NeckWall>();
            double radius = 0.055 * height;
            double unit = radius * HeadSize * (1 - HeadSmaller);
            D3 origin = Sub(frame.Origin, Scale(frame.Y, (Seat - HeadLift) * radius));
            HeadJaw jaw = HeadJaw.Of(join.Data, rig.Female, join.Morph);
            double lowest = double.PositiveInfinity;
            for (int k = 0; k < 13; k++) lowest = Math.Min(lowest, jaw.At(((double)k / 12) * Math.PI).Y);
            double from = lowest - HeadJaw.From;
            var local = new List<NeckPoint>();
            for (int vertex = 0; vertex < rig.Sources; vertex++)
            {
                int part = rig.Part[vertex];
                if (part != BaseRig.Neck && part != BaseRig.Trunk) continue;
                D3 d = Sub(At(placed, vertex), origin);
                double x = D3.Dot(d, frame.X) / unit, y = D3.Dot(d, frame.Y) / unit, z = D3.Dot(d, frame.Z) / unit;
                if (y > from) local.Add(new NeckPoint { Vertex = vertex, X = x, Y = y, Z = z, Angle = JsMath.Atan2(z, x) });
            }
            // the neck's own top round the head, as placed: its highest point in each of `bins` round, each bin's the most of its own and its neighbours'
            const int bins = 24;
            var highest = new double[bins];
            for (int b = 0; b < bins; b++) highest[b] = double.NegativeInfinity;
            int BinOf(double angle) => Math.Min(bins - 1, (int)Math.Floor((Math.Abs(angle) / Math.PI) * bins));
            foreach (NeckPoint point in local) highest[BinOf(point.Angle)] = Math.Max(highest[BinOf(point.Angle)], point.Y);
            var filled = new double[bins];
            for (int b = 0; b < bins; b++) filled[b] = Math.Max(Math.Max(highest[b], highest[Math.Max(0, b - 1)]), highest[Math.Min(bins - 1, b + 1)]);
            bool Finite(double v) => !double.IsInfinity(v) && !double.IsNaN(v);
            for (int pass = 0; pass < bins; pass++)
            {
                bool any = false;
                foreach (double v in filled) if (!Finite(v)) { any = true; break; }
                if (!any) break;
                for (int b = 0; b < bins; b++) if (!Finite(filled[b])) filled[b] = Math.Max(filled[Math.Max(0, b - 1)], filled[Math.Min(bins - 1, b + 1)]);
            }
            double OwnTop(double angle)
            {
                double at = Math.Min(bins - 1, Math.Max(0, (Math.Abs(angle) / Math.PI) * bins - 0.5));
                int low = (int)Math.Floor(at);
                int high = Math.Min(bins - 1, low + 1);
                return filled[low] + (filled[high] - filled[low]) * (at - low);
            }
            // the neck's open top, the base mesh's edge under the head: points on an edge only one triangle uses
            var edges = new Dictionary<long, int>();
            int[] tri = rig.Triangles;
            for (int corner = 0; corner < tri.Length; corner += 3)
            {
                for (int k = 0; k < 3; k++)
                {
                    int a = rig.RenderSource[tri[corner + k]], b = rig.RenderSource[tri[corner + (k + 1) % 3]];
                    if (a == b) continue;
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    edges.TryGetValue(key, out int uses);
                    edges[key] = uses + 1;
                }
            }
            var rim = new HashSet<int>();
            foreach (var edge in edges) if (edge.Value == 1) { rim.Add((int)(edge.Key >> 32)); rim.Add((int)(edge.Key & 0xffffffff)); }
            foreach (NeckPoint p in local)
            {
                JawPoint line = jaw.At(p.Angle);
                double own = OwnTop(p.Angle);
                double top = line.Y + HeadJaw.Rise;
                double baseY = line.Y - HeadJaw.Band;
                double span = own - baseY;
                double up = p.Y;
                if (p.Y > baseY && span > 1e-3)
                {
                    double curve = (top - own) / (span * span);
                    up = 2 * top - own - baseY > 0 ? p.Y + curve * JsMath.Pow(p.Y - baseY, 2) : baseY + ((p.Y - baseY) * (top - baseY)) / span;
                }
                double rho = JsMath.Hypot(p.X, p.Z);
                double weight = 1 - Smooth(HeadJaw.ReachFrom, HeadJaw.ReachTo, rho / line.R);
                double lifted = rim.Contains(p.Vertex) && weight >= 1 ? top : Math.Min(top, p.Y + (up - p.Y) * weight);
                double over = lifted - line.Y;
                // (less the under-jaw's inset: the neck's top lies in under the jaw's body, where the head's skirt now ends, HeadJaw.Inset)
                double edge = line.Fill - line.Inset + line.Slope * over - HeadJaw.MarginAt(line) * Smooth(-HeadJaw.Clear, 0, over) - (HeadJaw.Inward * JsMath.Pow(Math.Max(0, over), 2)) / HeadJaw.Rise;
                // (Unity: on a mended neck just under the line the neck stands this much out over the skirt's hem, where the head's wall is the neck's own, so no lip of the head shows round the nape)
                if (overHem > 0) edge += overHem * line.Wall * Smooth(-0.35, -0.1, over) * (1 - Smooth(-0.04, 0.02, over));
                // (Unity: and the mended neck keeps its own girth nearer up to the line there: drawn to the head's from 4 cm under it, a true neck was a stalk under the nape)
                double firm = overHem > 0 && rho > edge ? line.Y - HeadJaw.Band * (1 - 0.5 * line.Wall) : baseY;
                // (and where it is thinner than the head over it, the jaw's angle above all, it is brought out to the head's whole line by the skirt's own end: short of it, the skirt's inside was
                // seen from behind under the ear, and the jaw's angle stood off as a flap)
                double toward = Smooth(firm, overHem > 0 && rho < edge ? line.Y - 0.16 : line.Y, lifted) * (edge / Math.Max(1e-6, rho) - 1);
                double drawnIn = Math.Max(weight, Smooth(line.Y - HeadJaw.Band / 2, line.Y, lifted)) * toward;
                double kept = Smooth(0, HeadJaw.Tuck * HeadJaw.Rise, over) * (edge / Math.Max(1e-6, rho) - 1);
                double scale = 1 + (rho > edge ? drawnIn + (kept - drawnIn) * (HeadJaw.Tuck != 0 ? line.Wall * weight : 0) : weight * toward);
                D3 moved = Add(origin, Add(Scale(frame.Y, lifted * unit), Add(Scale(frame.X, p.X * scale * unit), Scale(frame.Z, p.Z * scale * unit))));
                placed[p.Vertex * 3] = (float)moved.X; placed[p.Vertex * 3 + 1] = (float)moved.Y; placed[p.Vertex * 3 + 2] = (float)moved.Z;
                double share = Smooth(line.Y - HeadJaw.Shade, line.Y, lifted) * weight;
                if (share > 0 && rho > 1e-6)
                {
                    D3 wall = D3.Normalize(Sub(Add(Scale(frame.X, p.X / rho), Scale(frame.Z, p.Z / rho)), Scale(frame.Y, line.Slope)));
                    normals[p.Vertex] = new NeckWall { Normal = wall, Share = share };
                }
            }
            return normals;
        }

        private struct NeckPoint
        {
            public int Vertex;
            public double X, Y, Z, Angle;
        }

        // ================================================================================================================ shoulderPlus

        /// <summary>basebody.js shoulderPlus (:1592-1859), design 'D2' (the page's own).</summary>
        private static void ShoulderPlus(BaseRig rig, BaseRecord rec, D3[] joints, BindJoints bind, PartFrame[] frames, float[] placed, List<int>[] neighbours,
            double height, double waste, double neckGirth)
        {
            bool female = rig.Female;
            double sIn = female ? FemaleIn : In, sDeltoid = female ? FemaleDeltoid : Deltoid, sArm = female ? FemaleArm : Arm;
            double scale = height / 1.8;
            int count = rig.Sources;
            PartFrame trunk = frames[BaseRig.Trunk], neck = frames[BaseRig.Neck];
            var shifts = new float[count * 3];
            int[] armOf = { BaseRig.LUpper, BaseRig.RUpper };
            D3[] shoulderJoint = { joints[P.LShoulder], joints[P.RShoulder] };
            double[] sideAcross = new double[2];
            for (int s = 0; s < 2; s++) { AxisCoords(trunk, shoulderJoint[s], out _, out _, out double a); sideAcross[s] = a; }

            double neckR = 0;
            int neckN = 0;
            for (int vertex = 0; vertex < count; vertex++)
            {
                if (rig.Part[vertex] != BaseRig.Neck) continue;
                AxisCoords(neck, At(placed, vertex), out double t, out double x, out double y);
                if (t < 0.25) { neckR += JsMath.Hypot(x, y); neckN++; }
            }
            neckR = neckN > 0 ? neckR / neckN : 0.06 * scale;

            // each arm's mean radius about its own axis, by fifths of its t (for the girth floor)
            var armSum = new Dictionary<long, double>();
            var armCount = new Dictionary<long, int>();
            for (int vertex = 0; vertex < count; vertex++)
            {
                int part = rig.Part[vertex];
                if (part != BaseRig.LUpper && part != BaseRig.RUpper) continue;
                AxisCoords(frames[part], At(placed, vertex), out double t, out double x, out double y);
                long key = part * 100000L + (long)Js.Round(t / 0.2) + 50000;
                armSum.TryGetValue(key, out double sum);
                armCount.TryGetValue(key, out int cnt);
                armSum[key] = sum + JsMath.Hypot(x, y);
                armCount[key] = cnt + 1;
            }
            double ArmFloorAt(double t)
            {
                double u = Math.Min(1, Math.Max(0, (t - 0.3) / (0.7 - 0.3)));
                return ArmFloorFrom + (ArmFloorTo - ArmFloorFrom) * u;
            }
            bool ArmPart(int p) => p == BaseRig.LUpper || p == BaseRig.LFore || p == BaseRig.RUpper || p == BaseRig.RFore;
            bool UpperPart(int p) => p == BaseRig.LUpper || p == BaseRig.RUpper;
            D3 head = bind.GameHead;

            for (int vertex = 0; vertex < count; vertex++)
            {
                int part = rig.Part[vertex];
                D3 p = At(placed, vertex);
                if (part == BaseRig.Neck)
                {
                    AxisCoords(neck, p, out double tN, out double xN, out double yN);
                    D3 shift = Scale(trunk.Axis, -Trap * scale * (1 - Smooth(0, 0.6, tN)));
                    double tuck = NeckTuck * Smooth(0.5, 0.95, tN);
                    shift = Add(shift, Add(Scale(neck.DepthAxis, -xN * tuck), Scale(neck.WidthAxis, -yN * tuck)));
                    shift = Add(shift, HeadHolds(Add(p, shift), head, height, tN, xN, yN));
                    {
                        D3 after = Add(p, shift);
                        double along = D3.Dot(Sub(after, head), neck.Axis);
                        double plane = -NeckCut * 0.055 * height * (1 - HeadSmaller);
                        if (along > plane) shift = Add(shift, Scale(neck.Axis, -(along - plane) * Smooth(0.2, 0.5, tN)));
                    }
                    SetShift(shifts, vertex, shift);
                    continue;
                }
                AxisCoords(trunk, p, out double tT, out _, out double yT);
                int sideIndex = yT * sideAcross[0] > 0 ? 0 : 1;
                int sidePart = armOf[sideIndex];
                PartFrame sideFrame = frames[sidePart];
                AxisCoords(sideFrame, p, out double tA, out double xA, out double yA);
                double rA = JsMath.Hypot(xA, yA);
                if (rA == 0 || double.IsNaN(rA)) rA = 1e-9;
                D3 radialA = Add(Scale(sideFrame.DepthAxis, xA / rA), Scale(sideFrame.WidthAxis, yA / rA));
                D3 shiftV = D3.Zero;
                double outTrunk = Math.Abs(yT) / Math.Abs(sideAcross[sideIndex]);
                double top = Smooth(0.78, 0.9, tT);
                int part2 = rig.Part2[vertex];
                bool isArm = ArmPart(part) || (rig.Blend[vertex] > 0 && ArmPart(part2));
                double armRoot = isArm ? 1 - Smooth(0.2, 0.4, tA) : 0;
                double zone = Math.Max(top * Smooth(0.3, 0.7, outTrunk), armRoot);
                if (!isArm) shiftV = Add(shiftV, Scale(trunk.WidthAxis, -Js.Sign(yT) * sIn * scale * top * Smooth(0.3, 0.7, outTrunk)));
                AxisCoords(neck, p, out _, out double nx, out double ny);
                double offNeck = Smooth(neckR * 0.95, neckR * 1.35, JsMath.Hypot(nx, ny));
                double near = 1 - SlopeNeck * waste * (1 - Math.Min(1, outTrunk));
                double lateralKeep = near * (1 - (1 - TrapKeep) * Math.Min(1, outTrunk)) + (Slope * waste * Math.Min(1, outTrunk)) / Trap;
                double trap = Trap * scale * top * (offNeck * lateralKeep + (1 - offNeck)) * (isArm ? 1 - Smooth(-0.2, 0.1, tA) : 1);
                shiftV = Add(shiftV, Scale(trunk.Axis, -trap));
                if (isArm || zone > 0)
                {
                    double outer = -Js.Sign(yT) * D3.Dot(radialA, trunk.WidthAxis);
                    double capW = (1 - Smooth(0.25, 0.45, tA)) * Smooth(-0.45, -0.15, tA);
                    double keepShare = Math.Min(1, sDeltoid * (DeltoidBy0 + (DeltoidBy1 - DeltoidBy0) * Math.Min(1, rec.ShoulderKeep)) * (1 - DeltoidWaste * waste));
                    if (outer > 0 && capW > 0) shiftV = Add(shiftV, Scale(radialA, -(1 - keepShare) * 0.35 * rA * outer * capW));
                    D3 rel = Sub(p, shoulderJoint[sideIndex]);
                    double u = -Js.Sign(yT) * D3.Dot(rel, trunk.WidthAxis) * -1;
                    double lateral = Math.Abs(D3.Dot(rel, trunk.WidthAxis));
                    double up = Math.Max(0, D3.Dot(rel, trunk.Axis));
                    double r = JsMath.Hypot(lateral, up);
                    if (r > 1e-6 && r < 0.09 * scale && u != 0)
                    {
                        double cc = lateral / r, ss = up / r;
                        double square = 1 / JsMath.Pow(JsMath.Pow(cc, 4) + JsMath.Pow(ss, 4), 0.25);
                        double grow = Square * (1 - waste) * (square - 1) * (1 - Smooth(0.05 * scale, 0.09 * scale, r));
                        D3 dir = D3.Normalize(Add(Scale(trunk.WidthAxis, Js.Sign(D3.Dot(rel, trunk.WidthAxis)) * cc), Scale(trunk.Axis, ss)));
                        shiftV = Add(shiftV, Scale(dir, r * grow));
                    }
                    if (isArm && tA > -0.05 && tA < 0.45)
                    {
                        double sign = Js.Sign(D3.Dot(sideFrame.WidthAxis, trunk.WidthAxis) * -Js.Sign(yT));
                        if (sign == 0 || double.IsNaN(sign)) sign = 1;
                        double angle = JsMath.Atan2(yA, xA) * sign;
                        double Groove(double a) => JsMath.Pow(Math.Max(0, 1 - JsMath.Pow((angle - a) / 0.3, 2)), 2);
                        double alongE = Smooth(-0.05, 0.08, tA) * (1 - Smooth(0.3, 0.45, tA));
                        double depth = Edge * scale * (0.6 + 1.4 * Math.Min(1, rec.ShoulderKeep)) * alongE * (Groove(0.6) + Groove(Math.PI - 0.6));
                        shiftV = Add(shiftV, Scale(radialA, -depth));
                    }
                }
                if (!isArm)
                {
                    D3 rel = Sub(p, shoulderJoint[sideIndex]);
                    double below = -D3.Dot(rel, trunk.Axis);
                    double fore = D3.Dot(rel, trunk.DepthAxis);
                    double depthW = JsMath.Pow(Math.Max(0, 1 - JsMath.Pow(fore / (0.06 * scale), 2)), 2);
                    const double pitTo = 0.14;
                    double heightW = Smooth(0.02 * scale, 0.05 * scale, below) * (1 - Smooth((pitTo - 0.04) * scale, pitTo * scale, below));
                    double nearW = Smooth(0.55, 0.8, outTrunk);
                    shiftV = Add(shiftV, Scale(trunk.WidthAxis, -Js.Sign(yT) * Pit * scale * depthW * heightW * nearW));
                }
                if (isArm)
                {
                    // (`frames[partName] ?? side.frame`: a trunk point that blends into an arm is thinned about the trunk's own axis, as the source has it)
                    PartFrame ownFrame = frames[part];
                    AxisCoords(ownFrame, p, out double t, out double x, out double y);
                    double ease0 = UpperPart(part) ? Smooth(ArmFrom, ArmTo, t) : 1;
                    double k = (1 - sArm) * ease0;
                    if (UpperPart(part))
                    {
                        long key = part * 100000L + (long)Js.Round(t / 0.2) + 50000;
                        if (armSum.TryGetValue(key, out double sum))
                        {
                            double mean = sum / armCount[key];
                            double floor = ArmFloorAt(t) * (height / 1.68) * (female ? 1 : MaleGirth) * (1 + FloorBy * (1 - waste)) / (2 * Math.PI);
                            k += (Math.Min(k, Math.Max(-FloorGrow, 1 - floor / mean)) - k) * waste;
                        }
                    }
                    shiftV = Add(shiftV, Add(Scale(ownFrame.DepthAxis, -x * k), Scale(ownFrame.WidthAxis, -y * k)));
                }
                SetShift(shifts, vertex, shiftV);
            }

            // the chest's width brought to the loft's ring (round 13)
            {
                const int stops = BaseRig.Stops;
                double from = rig.Spans[0], to = rig.Spans[1];
                double RingWidth(double t)
                {
                    double span = to - from;
                    double at = Math.Min(stops, Math.Max(0, (t - from) / (span == 0 ? 1 : span) * stops));
                    int index = Math.Min(stops - 1, (int)Math.Floor(at));
                    double w0 = rec.Rings[index * 3 + 1], w1 = rec.Rings[(index + 1) * 3 + 1];
                    return w0 + (w1 - w0) * (at - index);
                }
                double bin = ChestRows * rig.Spacing;
                var widest = new Dictionary<int, double>();
                for (int vertex = 0; vertex < count; vertex++)
                {
                    int part = rig.Part[vertex];
                    bool blendArm = rig.Blend[vertex] > 0 && (UpperPart(rig.Part2[vertex]) || rig.Part2[vertex] == BaseRig.LFore || rig.Part2[vertex] == BaseRig.RFore);
                    if (part != BaseRig.Trunk || blendArm) continue;
                    D3 p = new D3((double)placed[vertex * 3] + shifts[vertex * 3], (double)placed[vertex * 3 + 1] + shifts[vertex * 3 + 1], (double)placed[vertex * 3 + 2] + shifts[vertex * 3 + 2]);
                    AxisCoords(trunk, p, out double t, out _, out double across);
                    int row = (int)Js.Round(t / bin);
                    widest.TryGetValue(row, out double was);
                    widest[row] = Math.Max(was, Math.Abs(across));
                }
                double RatioAt(double t)
                {
                    double sum = 0;
                    int n = 0;
                    for (int k = -1; k <= 1; k++)
                    {
                        int row = (int)Js.Round(t / bin) + k;
                        if (widest.TryGetValue(row, out double ownWidth) && ownWidth > 0)
                        {
                            sum += RingWidth(row * bin) / ownWidth;
                            n++;
                        }
                    }
                    return n > 0 ? sum / n : 1;
                }
                for (int vertex = 0; vertex < count; vertex++)
                {
                    int part = rig.Part[vertex];
                    if (part == BaseRig.Neck) continue;
                    D3 p = new D3((double)placed[vertex * 3] + shifts[vertex * 3], (double)placed[vertex * 3 + 1] + shifts[vertex * 3 + 1], (double)placed[vertex * 3 + 2] + shifts[vertex * 3 + 2]);
                    AxisCoords(trunk, p, out double t, out _, out double across);
                    double weight = Smooth(ChestFrom0, ChestFrom1, t) * (1 - Smooth(ChestTo0, ChestTo1, t));
                    if (weight <= 0) continue;
                    double k = 1 + Chest * weight * (RatioAt(t) - 1);
                    if (ArmPart(part)) continue;
                    double move = across * (k - 1);
                    shifts[vertex * 3] = (float)((double)shifts[vertex * 3] + trunk.WidthAxis.X * move);
                    shifts[vertex * 3 + 1] = (float)((double)shifts[vertex * 3 + 1] + trunk.WidthAxis.Y * move);
                    shifts[vertex * 3 + 2] = (float)((double)shifts[vertex * 3 + 2] + trunk.WidthAxis.Z * move);
                }
            }
            float[] smoothed = Laplacian(shifts, neighbours, ShoulderSmooth / 2);
            for (int i = 0; i < placed.Length; i++) placed[i] = (float)((double)placed[i] + smoothed[i]);

            // the neck's girth, after the moves above are smoothed in
            if (neckGirth > 0)
            {
                var pts = new List<double>();
                for (int vertex = 0; vertex < count; vertex++)
                {
                    if (rig.Part[vertex] != BaseRig.Neck) continue;
                    AxisCoords(neck, At(placed, vertex), out double t, out double x, out double y);
                    if (t > NeckBand0 && t < NeckBand1) { pts.Add(x); pts.Add(y); }
                }
                if (pts.Count / 2 > 6)
                {
                    int m = pts.Count / 2;
                    double cx = 0, cy = 0;
                    for (int i = 0; i < m; i++) cx += pts[i * 2];
                    for (int i = 0; i < m; i++) cy += pts[i * 2 + 1];
                    cx /= m; cy /= m;
                    var sx = new double[24];
                    var sy = new double[24];
                    var sr = new double[24];
                    var has = new bool[24];
                    for (int i = 0; i < m; i++)
                    {
                        double x = pts[i * 2], y = pts[i * 2 + 1];
                        int k = (int)Math.Floor((JsMath.Atan2(y - cy, x - cx) + Math.PI) / (2 * Math.PI) * 24) % 24;
                        double r = JsMath.Hypot(x - cx, y - cy);
                        if (!has[k] || r > sr[k]) { has[k] = true; sx[k] = x; sy[k] = y; sr[k] = r; }
                    }
                    var ringX = new List<double>();
                    var ringY = new List<double>();
                    for (int k = 0; k < 24; k++) if (has[k]) { ringX.Add(sx[k]); ringY.Add(sy[k]); }
                    double length = 0;
                    for (int i = 0; i < ringX.Count; i++)
                    {
                        int j = (i + 1) % ringX.Count;
                        length += JsMath.Hypot(ringX[j] - ringX[i], ringY[j] - ringY[i]);
                    }
                    double kk = Math.Min(NeckMost1, Math.Max(NeckMost0, neckGirth / (length == 0 ? neckGirth : length)));
                    for (int vertex = 0; vertex < count; vertex++)
                    {
                        if (rig.Part[vertex] != BaseRig.Neck) continue;
                        AxisCoords(neck, At(placed, vertex), out double t, out double x, out double y);
                        double weight = Smooth(NeckEase0, NeckEase1, t) * (1 - Smooth(NeckEase2, NeckEase3, t));
                        double grow = (kk - 1) * weight;
                        placed[vertex * 3] = (float)(placed[vertex * 3] + (neck.DepthAxis.X * (x - cx) + neck.WidthAxis.X * (y - cy)) * grow);
                        placed[vertex * 3 + 1] = (float)(placed[vertex * 3 + 1] + (neck.DepthAxis.Y * (x - cx) + neck.WidthAxis.Y * (y - cy)) * grow);
                        placed[vertex * 3 + 2] = (float)(placed[vertex * 3 + 2] + (neck.DepthAxis.Z * (x - cx) + neck.WidthAxis.Z * (y - cy)) * grow);
                    }
                }
            }
        }

        private static void SetShift(float[] shifts, int vertex, in D3 shift)
        {
            shifts[vertex * 3] = (float)shift.X; shifts[vertex * 3 + 1] = (float)shift.Y; shifts[vertex * 3 + 2] = (float)shift.Z;
        }

        // ================================================================================================================ normals and weights

        /// <summary>
        /// loftbody.js weldBaseNormals (:4886): the points drawn more than once given one normal (the mean of theirs), then smoothed over the surface.
        /// <paramref name="start"/>: where the skin begins in <paramref name="normals"/> (the lofted armour adds it after its pieces: FitFinish).
        /// </summary>
        internal static void WeldNormals(float[] normals, BaseRig rig, int start = 0)
        {
            int n = rig.Sources;
            var current = new double[n * 3];
            for (int index = 0; index < rig.Render; index++)
            {
                int to = rig.RenderSource[index] * 3;
                for (int axis = 0; axis < 3; axis++) current[to + axis] += normals[(start + index) * 3 + axis];
            }
            List<int>[] neighbours = Neighbours(rig);
            for (int pass = 0; pass < NormalPasses; pass++)
            {
                var next = new double[n * 3];
                for (int source = 0; source < n; source++)
                {
                    double own = JsMath.Hypot(current[source * 3], current[source * 3 + 1], current[source * 3 + 2]);
                    if (own == 0 || double.IsNaN(own)) own = 1;
                    for (int axis = 0; axis < 3; axis++) next[source * 3 + axis] = current[source * 3 + axis] / own;
                    List<int> list = neighbours[source];
                    for (int k = 0; k < list.Count; k++)
                    {
                        int other = list[k];
                        if (other == source) continue;
                        double length = JsMath.Hypot(current[other * 3], current[other * 3 + 1], current[other * 3 + 2]);
                        if (length == 0 || double.IsNaN(length)) length = 1;
                        for (int axis = 0; axis < 3; axis++) next[source * 3 + axis] += current[other * 3 + axis] / length;
                    }
                }
                current = next;
            }
            for (int index = 0; index < rig.Render; index++)
            {
                int from = rig.RenderSource[index] * 3;
                double length = JsMath.Hypot(current[from], current[from + 1], current[from + 2]);
                if (length == 0 || double.IsNaN(length)) length = 1;
                for (int axis = 0; axis < 3; axis++) normals[(start + index) * 3 + axis] = (float)(current[from + axis] / length);
            }
        }

        /// <summary>loftbody.js baseHeatWeights (:3660): the model's bone-heat weights, the trunk bone's share parted among the pelvis, spine and chest by their distance weights.</summary>
        private static void HeatWeights(BaseRig rig, BodyRecord body, float[] positions, BoneFrame[] frames, int[] skinIndex, float[] skinWeight)
        {
            int count = rig.Render;
            var trunkIndex = new int[count * 4];
            var trunkWeight = new float[count * 4];
            // A rigid breastplate (LOFT.plateBreastplate): the trunk's points on the span it covers ride the chest bone alone (loftbody.js abdomen :5067) and keep
            // their distance weights; so does every copy of the point (:3412-3417: all take the bones of the copy drawn in the point's own part's tile, else the first).
            var rigid = new bool[count];
            if (body.Has(BodyRecord.Breastplate))
            {
                var chosen = new int[rig.Sources];
                for (int s = 0; s < chosen.Length; s++) chosen[s] = -1;
                for (int i = 0; i < count; i++)
                {
                    int source = rig.RenderSource[i];
                    if (rig.RenderPart[i] == rig.Part[source] || chosen[source] < 0) chosen[source] = i;
                }
                for (int i = 0; i < count; i++)
                {
                    int copy = chosen[rig.RenderSource[i]];
                    double t = rig.RenderT[copy];
                    rigid[i] = rig.RenderPart[copy] == BaseRig.Trunk && t >= body.BreastplateFrom && t <= body.BreastplateTo;
                }
            }
            var allowed = new List<int>(count);
            for (int i = 0; i < count; i++) allowed.Add(rigid[i] ? 3 : 1);
            LoftBody.SkinWeights(positions, frames, allowed, trunkIndex, trunkWeight);
            var keys = new int[32];
            var values = new double[32];
            for (int vertex = 0; vertex < count; vertex++)
            {
                if (rigid[vertex])
                {
                    for (int slot = 0; slot < 4; slot++) { skinIndex[vertex * 4 + slot] = trunkIndex[vertex * 4 + slot]; skinWeight[vertex * 4 + slot] = trunkWeight[vertex * 4 + slot]; }
                    continue;
                }
                int source = rig.RenderSource[vertex];
                int used = 0;
                void Mix(int bone, double w)
                {
                    for (int k = 0; k < used; k++) if (keys[k] == bone) { values[k] = values[k] + w; return; }
                    keys[used] = bone; values[used] = w; used++;
                }
                for (int h = rig.HeatStart[source]; h < rig.HeatStart[source + 1]; h++)
                {
                    double w = rig.HeatWeight[h];
                    int bone = rig.HeatBones[rig.HeatBone[h]];
                    if (bone < 0)
                    {
                        for (int slot = 0; slot < 4; slot++)
                        {
                            float share = trunkWeight[vertex * 4 + slot];
                            if (share > 0) Mix(trunkIndex[vertex * 4 + slot], w * share);
                        }
                    }
                    else Mix(bone, w);
                }
                double sharp = ArmpitSharpness(new D3(positions[vertex * 3], positions[vertex * 3 + 1], positions[vertex * 3 + 2]), frames);
                if (sharp > 0)
                {
                    double arm = 0, total = 0;
                    for (int k = 0; k < used; k++)
                    {
                        total += values[k];
                        if (IsArm(keys[k])) arm += values[k];
                    }
                    double share = total > 0 ? arm / total : 0;
                    if (share > 0 && share < 1)
                    {
                        double power = 1 + ArmpitSharpen * sharp;
                        double sp = JsMath.Pow(share, power);
                        double sharpened = sp / (sp + JsMath.Pow(1 - share, power));
                        for (int k = 0; k < used; k++) values[k] = values[k] * (IsArm(keys[k]) ? sharpened / share : (1 - sharpened) / (1 - share));
                    }
                }
                // [...mix].sort((a, b) => b[1] - a[1]).slice(0, 4): stable, the heaviest first
                var order = new int[32];
                for (int i = 0; i < used; i++)
                {
                    int at = i;
                    while (at > 0 && values[order[at - 1]] - values[i] < 0) { order[at] = order[at - 1]; at--; }
                    order[at] = i;
                }
                int kept = Math.Min(4, used);
                double sum = 0;
                for (int slot = 0; slot < kept; slot++) sum += values[order[slot]];
                if (sum == 0) sum = 1;
                for (int slot = 0; slot < 4; slot++)
                {
                    skinIndex[vertex * 4 + slot] = slot < kept ? keys[order[slot]] : 0;
                    skinWeight[vertex * 4 + slot] = slot < kept ? (float)(values[order[slot]] / sum) : 0f;
                }
            }
        }

        /// <summary>
        /// The crowd mesh's weights (loftbody.js :6393 with no bone-heat weights, so none of baseHeatWeights and none of blendShoulders: `heat` is an array of nulls, a
        /// truthy one): each point's by distance to the bones (bodymesh.js skinWeightsSteps) among the bones its point's list allows, as addBaseSkin gives it
        /// (:3407-3417): the trunk's points the abdomen's list (:5067: the chest bone alone on a rigid breastplate's span, the pelvis, spine and chest where the
        /// ring is under the waist or the belly's front hangs, the torso and thighs under 0.55 of the trunk, any bone above), every other part's any bone; all
        /// copies of a source the list of the copy in its own part's tile, else the first.
        /// </summary>
        private static void CrowdWeights(BaseRig rig, BodyRecord body, float[] positions, BoneFrame[] frames, int[] skinIndex, float[] skinWeight)
        {
            // the lists of bodymesh.js' weights (LoftBody.Allowed): any bone, the pelvis-spine-chest, those and the thighs, the chest alone
            const int anyBones = 0, hanging = 1, torso = 2, chestOnly = 3;
            int count = rig.Render;
            bool plate = body.Has(BodyRecord.Breastplate);
            double belly = Math.Max(0, Math.Max(0, body.SkinRadius(BodyRecord.TrunkSegment) - body.MuscleRadius(BodyRecord.TrunkSegment)) - BellyFrom);
            var listOf = new int[count];
            for (int i = 0; i < count; i++)
            {
                if (rig.RenderPart[i] != BaseRig.Trunk) { listOf[i] = anyBones; continue; }
                double t = rig.RenderT[i], front = JsMath.Cos(rig.RenderAngle[i]);
                if (plate && t >= body.BreastplateFrom && t <= body.BreastplateTo) listOf[i] = chestOnly;
                else listOf[i] = t < -0.12 || (belly > 0 && front > 0.2) ? hanging : t < 0.55 ? torso : anyBones;
            }
            var chosen = new int[rig.Sources];
            for (int s = 0; s < chosen.Length; s++) chosen[s] = -1;
            for (int i = 0; i < count; i++)
            {
                int source = rig.RenderSource[i];
                if (rig.RenderPart[i] == rig.Part[source] || chosen[source] < 0) chosen[source] = i;
            }
            var allowed = new List<int>(count);
            for (int i = 0; i < count; i++) allowed.Add(listOf[chosen[rig.RenderSource[i]]]);
            LoftBody.SkinWeights(positions, frames, allowed, skinIndex, skinWeight);
        }

        private static bool IsArm(int bone) => bone == Rig.LUpperArm || bone == Rig.LForearm || bone == Rig.RUpperArm || bone == Rig.RForearm;

        /// <summary>loftbody.js armpitSharpness (:3714): how much of LOFT.armpit's narrowing a point gets, 0 to 1: the nearer upper arm's armpit zone.</summary>
        internal static double ArmpitSharpness(in D3 point, BoneFrame[] frames)
        {
            double most = 0;
            for (int side = 0; side < 2; side++)
            {
                BoneFrame frame = frames[side == 0 ? Rig.LUpperArm : Rig.RUpperArm];
                BoneFrame chest = frames[Rig.Chest];
                double length = D3.Length(Sub(frame.End, frame.Origin));
                if (length == 0 || double.IsNaN(length)) length = 1;
                D3 rel = Sub(point, frame.Origin);
                double t = D3.Dot(rel, frame.Y) / length;
                D3 off = Sub(rel, Scale(frame.Y, t * length));
                double inward = D3.Dot(off, D3.Normalize(Sub(chest.Origin, frame.Origin)));
                if (inward <= 0) continue;
                most = Math.Max(most, Smooth(ArmpitFrom0, ArmpitFrom1, t) * (1 - Smooth(ArmpitTo0, ArmpitTo1, t)));
            }
            return most;
        }
    }
}
