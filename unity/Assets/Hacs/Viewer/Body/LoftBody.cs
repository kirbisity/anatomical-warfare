using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// A man's skin as src/loftbody.js lofts it for the body style 'lofted' (bodystyles.js): <c>buildLoftBody(body)</c> for a man drawn in full,
    /// <c>buildLoftBody(body, { lowDetail: true })</c> for a man of a crowd (render.js detailedView `simple`). Of what the JS builds, the skin
    /// alone (the parts lofted with a `part`: trunk, neck, arms and legs; its regions 'skin'), in the JS world's axes and in its vertex
    /// and triangle order; the clothes and armour lofted over it are another slice's.
    /// <para>The source (loftbody.js buildLoftBodySteps, the plain loft: no sculpt, not faceted): the trunk's profiles :5012-5047, its bones
    /// (abdomen, the breastplate's chest-only span) :5054-5067, its rings (the apron under a hanging belly, the starved man's rib rings)
    /// :5097-5132, the neck :5766, the arms :5828-5862, the legs :6033-6051 and :6112-6119; loft :1009-1127 and along :1194-1208; relax
    /// (bodymesh.js :314-344, the skin only, loftbody.js :6193-6204); computeNormals :1442-1457; skinWeightsSteps (bodymesh.js :279-305).</para>
    /// Built once per body (it allocates); the result's arrays are what the renderer uploads.
    /// </summary>
    public static class LoftBody
    {
        // ---- LOFT (loftbody.js :90-640): the constants the skin reads
        private const double Sides = 18, RowDensity = 1.4;
        private const double WastingFrom = 0.135, WastingSpan = 0.03;
        private const double BellyFrom = 0.035, BellyScale = 0.9, BellyDrop = 2.2;
        private const double CorsetCinch = 0.26, CorsetAt = 0.32, CorsetSpan = 0.13;
        private const int RelaxPasses = 2;
        private const double RelaxAmount = 0.3;
        // LOFT.ribBand and skinrules.js RULES.ribSpacing
        private const double RibSpanFrom = 0.45, RibSpanTo = 0.93, RibDroop = 0.04, RibSpacing = 0.041;
        private static readonly double[] RibPhases = { 0.29, 0.79 };
        // bodymesh.js MESH
        private const double WeightPower = 6;
        private const int MaxInfluences = 4;

        // the bones a vertex may take (loftbody.js abdomen's lists; Any: every bone)
        private const int Any = 0, Hanging = 1, Torso = 2, ChestOnly = 3;
        private static readonly int[][] Allowed =
        {
            null,
            new[] { Rig.Pelvis, Rig.Spine, Rig.Chest },
            new[] { Rig.Pelvis, Rig.Spine, Rig.Chest, Rig.LThigh, Rig.RThigh },
            new[] { Rig.Chest },
        };

        /// <summary>The skin parts in the order they are lofted (and their vertices lie).</summary>
        public static readonly string[] PartNames = { "trunk", "neck", "lUpper", "lFore", "lThigh", "lShin", "rUpper", "rFore", "rThigh", "rShin" };

        /// <summary>Build the skin of <paramref name="body"/>: in full, or a crowd's (<paramref name="lowDetail"/>).</summary>
        public static LoftMesh Build(BodyRecord body, bool lowDetail)
        {
            var rig = new Rig(body);
            var mesh = new Builder();
            // Low detail (a crowd): fewer sides and rows, still smooth.
            int sides = lowDetail ? (int)Js.Round(Sides * 0.6) : (int)Sides;
            double rows = lowDetail ? RowDensity * 0.6 : RowDensity;
            int Count(double n) => (int)Math.Max(2, Js.Round(n * rows));
            D3[] points = Rig.BindPoints(body);
            var frames = new BoneFrame[Rig.BoneCount];
            rig.BoneFrames(points, frames);
            double[] L = body.Lengths;
            D3 pelvis = points[P.Pelvis], neck = points[P.Neck];
            double build = body.Muscle(BodyRecord.TrunkSegment) / (body.Muscle(BodyRecord.TrunkSegment) + body.Fat(BodyRecord.TrunkSegment));
            // The trunk is a lean shape (from the radius without fat) under a layer of fat, laid on where fat goes.
            double R = body.MuscleRadius(BodyRecord.TrunkSegment);
            double fatLayer = Math.Max(0, body.SkinRadius(BodyRecord.TrunkSegment) - body.MuscleRadius(BodyRecord.TrunkSegment));
            bool female = body.Has(BodyRecord.Female);
            var forward = new D3(1, 0, 0);

            // Trunk: hips, waist, chest, shoulders, narrowing into the neck.
            double hipHalf = L[BodyRecord.HipSpan] / 2 + body.MuscleRadius(BodyRecord.LThighSegment) * 0.85;
            double neckR = L[BodyRecord.HeadRadius] * (0.44 + 0.12 * body.NeckIndex);
            double hipFat = female ? 1.6 : 1.1;
            double wasting = Math.Min(1, Math.Max(0, (WastingFrom - R) / WastingSpan));
            var leanWidth = new Profile(-0.12, hipHalf * 0.8, 0.02, hipHalf, 0.3, (L[BodyRecord.HipSpan] * 0.42 + R * 0.25) * (1 - 0.3 * wasting),
                0.62, (L[BodyRecord.ShoulderSpan] * 0.42 + 0.02) * (1 - 0.14 * wasting), 0.84, L[BodyRecord.ShoulderSpan] * 0.48 * (1 - 0.06 * wasting),
                0.94, L[BodyRecord.ShoulderSpan] * 0.4, 1.04, neckR * (1.7 + 0.5 * body.NeckIndex), 1.12, neckR * 1.15);
            var fatWidth = new Profile(-0.12, 0.9 * hipFat, 0.05, 1.25 * hipFat, 0.3, 1.55, 0.6, 1.05, 0.86, 0.55, 1.04, 0.45, 1.12, 0.25);
            var leanDepth = new Profile(-0.12, R * 0.5, 0.02, R * 0.62, 0.3, R * 0.55 * (1 - 0.3 * wasting), 0.62, R * 0.62 * (1 + 0.15 * build) * (1 - 0.1 * wasting),
                0.88, R * 0.52, 1.04, neckR * 1.3, 1.12, neckR * 1.05);
            var fatDepth = new Profile(-0.12, 0.8, 0.1, 1.05, 0.3, 1.45, 0.62, 0.95, 0.88, 0.5, 1.04, 0.6, 1.12, 0.35);
            // The belly carries forward of the spine as fat thickens.
            var leanOffset = new Profile(0, -0.012, 0.3, 0, 0.65, 0.012, 1, -0.01);
            var fatOffset = new Profile(0, 0.1, 0.25, 0.55, 0.45, 0.35, 0.65, 0.1, 1, 0);
            // Past a thick enough layer the abdomen bulges forward, then hangs as an apron in front of the thighs.
            double belly = Math.Max(0, fatLayer - BellyFrom);
            var bulge = new Profile(-0.12, 0.7, 0.15, 1, 0.4, 0.4, 0.6, 0);
            double hem = -0.12 - (belly * BellyDrop) / D3.Length(D3.Sub(neck, pelvis));
            // A corset cinches the waist.
            bool corseted = body.Has(BodyRecord.Corset);
            double Cinch(double u) => corseted ? 1 - CorsetCinch * JsMath.Exp(-JsMath.Pow((u - CorsetAt) / CorsetSpan, 2)) : 1;
            double BodyWidth(double u) => (leanWidth.At(u) + fatLayer * fatWidth.At(u)) * Cinch(u);
            double BodyDepth(double u) => (leanDepth.At(u) + fatLayer * fatDepth.At(u) + belly * BellyScale * bulge.At(u)) * Cinch(u);
            double BodyLean(double u) => leanOffset.At(u) + fatLayer * fatOffset.At(u) + belly * BellyScale * 0.8 * bulge.At(u);
            // 0 at the hem, 1 at the waistband.
            double Apron(double u) => Math.Sqrt(Math.Max(0, (u - hem) / (-0.12 - hem)));
            const double hemWidth = 0.55, hemDepth = 0.3;
            Func<double, double> width = u => u >= -0.12 ? BodyWidth(u) : BodyWidth(-0.12) * (hemWidth + (1 - hemWidth) * Apron(u));
            Func<double, double> depth = u => u >= -0.12 ? BodyDepth(u) : BodyDepth(-0.12) * (hemDepth + (1 - hemDepth) * Apron(u));
            Func<double, double> lean = u => u >= -0.12 ? BodyLean(u) : BodyLean(-0.12) + BodyDepth(-0.12) * 0.7 * (1 - Apron(u));
            // Skin weights go by distance: the abdomen bound to the torso alone, the apron to the pelvis and spine; a rigid breastplate's
            // span to the chest bone alone.
            bool hasBreastplate = body.Has(BodyRecord.Breastplate);
            double plateFrom = body.BreastplateFrom, plateTo = body.BreastplateTo;
            int Lumbar(double t, double front) => t < -0.12 || (belly > 0 && front > 0.2) ? Hanging : t < 0.55 ? Torso : Any;
            int Abdomen(double t, double front) => hasBreastplate && t >= plateFrom && t <= plateTo ? ChestOnly : Lumbar(t, front);

            int apronRings = (int)Js.Round((-0.12 - Math.Min(-0.12, hem)) * 10);
            // The plain loft of a starved man (LOFT.ribBand): a ring on each rib's crest and one in each groove. Not in a crowd.
            bool ribBand = body.Has(BodyRecord.Ribs) && !lowDetail;
            List<double> trunkStops = null;
            int trunkCount = Count(18) + apronRings;
            if (ribBand)
            {
                trunkStops = new List<double>();
                for (double t = Math.Min(-0.12, hem); t < RibSpanFrom; t += 0.05) trunkStops.Add(t);
                for (double rib = Math.Floor((RibSpanFrom + RibDroop) / RibSpacing); rib * RibSpacing - RibDroop < RibSpanTo; rib += 1)
                {
                    foreach (double phase in RibPhases)
                    {
                        double t = (rib + phase) * RibSpacing - RibDroop;
                        if (t > RibSpanFrom && t < RibSpanTo) trunkStops.Add(t);
                    }
                }
                for (double t = RibSpanTo; t < 1.12; t += 0.05) trunkStops.Add(t);
                trunkStops.Add(1.12);
            }
            var trunkRings = Along(pelvis, neck, forward, trunkCount, trunkStops, Math.Min(-0.12, hem), 1.12, depth, width, lean);
            mesh.Loft(trunkRings, sides, true, true, Abdomen, 0);

            // The neck (the roll of fat is the sculpt's: not in the plain loft).
            mesh.Loft(Along(neck, points[P.Head], forward, Count(3), null, -0.05, 0.6, u => neckR * 1, u => neckR * 1.05 * 1, null), sides, true, false, null, 1);

            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                int part = 2 + s * 4;
                D3 shoulder = points[left ? P.LShoulder : P.RShoulder];
                D3 elbow = points[left ? P.LElbow : P.RElbow];
                D3 hand = points[left ? P.LHand : P.RHand];
                int upperSegment = left ? BodyRecord.LUpperArmSegment : BodyRecord.RUpperArmSegment;
                int foreSegment = left ? BodyRecord.LForearmSegment : BodyRecord.RForearmSegment;
                double upperR = body.SkinRadius(upperSegment) * 1;
                double foreR = body.SkinRadius(foreSegment) * 1;
                double armBuild = body.Muscle(upperSegment) / (body.Muscle(upperSegment) + body.Fat(upperSegment));
                D3 armForward = frames[left ? Rig.LUpperArm : Rig.RUpperArm].X;
                // Deltoid cap, biceps and triceps (deeper than wide), the narrow elbow; its root closes to a point inside the shoulder.
                var upperDepth = new Profile(-0.3, upperR * 0.08, -0.06, upperR * 1.22, 0.15, upperR * 1.2, 0.5, upperR * (1 + 0.15 * armBuild), 0.9, upperR * 0.74, 1, upperR * 0.7);
                var upperWidth = new Profile(-0.3, upperR * 0.08 * 1.02, -0.06, upperR * 1.25, 0.15, upperR * 1.15, 0.5, upperR * 0.92, 1, upperR * 0.72);
                mesh.Loft(Along(shoulder, elbow, armForward, Count(10), null, -0.3, 1.0, upperDepth.At, upperWidth.At, null), sides, false, true, null, part);
                // Forearm: full below the elbow, tapering to the wrist inside the glove (or, bare, on into the back of the fist).
                double wrist = body.Has(BodyRecord.Gloved) ? 0.74 : 0.98;
                var foreDepth = new Profile(-0.04, upperR * 0.7, 0.2, foreR * 1.05, 0.74, foreR * 0.6, 0.98, foreR * 0.6);
                var foreWidth = new Profile(-0.04, upperR * 0.72, 0.2, foreR * 1.18, 0.74, foreR * 0.68, 0.98, foreR * 0.7);
                mesh.Loft(Along(elbow, hand, armForward, Count(8), null, -0.04, wrist, foreDepth.At, foreWidth.At, null), sides, true, true, null, part + 1);

                D3 hip = points[left ? P.LHip : P.RHip];
                D3 knee = points[left ? P.LKnee : P.RKnee];
                D3 foot = points[left ? P.LFoot : P.RFoot];
                double thighR = body.SkinRadius(left ? BodyRecord.LThighSegment : BodyRecord.RThighSegment) * 1;
                double shankR = body.SkinRadius(left ? BodyRecord.LShankSegment : BodyRecord.RShankSegment) * 1;
                D3 legForward = frames[left ? Rig.LThigh : Rig.RThigh].X;
                var thighDepth = new Profile(-0.14, thighR * 1.0, 0.1, thighR * 1.18, 0.5, thighR * 1.0, 0.92, thighR * 0.66, 1, shankR * 0.92);
                var thighWidth = new Profile(-0.14, thighR * 1.0, 0.1, thighR * 1.1, 0.5, thighR * 0.95, 1, shankR * 0.9);
                var thighOffset = new Profile(0, 0, 0.5, thighR * 0.08, 1, 0);
                mesh.Loft(Along(hip, knee, legForward, Count(10), null, -0.14, 1.0, thighDepth.At, thighWidth.At, thighOffset.At), sides, true, true, null, part + 2);
                // Shin and calf: the calf sits high and behind; the shin starts inside the thigh, so the knee bends without a seam.
                var shinDepth = new Profile(-0.12, shankR * 0.6, 0, shankR * 0.92, 0.28, shankR * 1.1, 0.7, shankR * 0.7, 0.97, shankR * 0.5);
                var shinWidth = new Profile(-0.12, shankR * 0.6, 0, shankR * 0.9, 0.28, shankR * 0.98, 0.97, shankR * 0.52);
                var shinOffset = new Profile(0, 0, 0.28, -shankR * 0.18, 0.7, -shankR * 0.05, 1, 0);
                mesh.Loft(Along(knee, foot, frames[left ? Rig.LShin : Rig.RShin].X, Count(10), null, -0.12, 0.97, shinDepth.At, shinWidth.At, shinOffset.At), sides, true, true, null, part + 3);
            }
            return mesh.Finish(frames);
        }

        // ---- profiles

        /// <summary>sculpt.js sculptProfile (loftbody.js stepProfile): eased stop to stop, flat at every stop (a smoothstep between each two).</summary>
        private sealed class Profile
        {
            private readonly double[] _u, _v;

            public Profile(params double[] stops)
            {
                _u = new double[stops.Length / 2];
                _v = new double[stops.Length / 2];
                for (int i = 0; i < _u.Length; i++) { _u[i] = stops[i * 2]; _v[i] = stops[i * 2 + 1]; }
            }

            public double At(double u)
            {
                if (u <= _u[0]) return _v[0];
                for (int index = 1; index < _u.Length; index++)
                {
                    double u0 = _u[index - 1], v0 = _v[index - 1], u1 = _u[index], v1 = _v[index];
                    if (u <= u1) return v0 + (v1 - v0) * Smooth(u0, u1, u);
                }
                return _v[_v.Length - 1];
            }

            // sculpt.js sculptSmooth, sculptClamp
            private static double Smooth(double low, double high, double x)
            {
                double t = Math.Min(1, Math.Max(0, (x - low) / (high - low)));
                return t * t * (3 - 2 * t);
            }
        }

        // ---- rings

        private struct Ring
        {
            public double T, Depth, Width;
            public D3 Center, DepthAxis, WidthAxis;
        }

        /// <summary>loftbody.js along: rings along a straight run from a to b, oriented by a forward axis (`count` rings, or at the t of `stops`).</summary>
        private static Ring[] Along(in D3 a, in D3 b, in D3 forward, int count, List<double> stops, double from, double to,
            Func<double, double> depthAt, Func<double, double> widthAt, Func<double, double> offsetAt)
        {
            D3 axis = D3.Normalize(D3.Sub(b, a));
            D3 depthAxis = D3.Normalize(D3.Sub(forward, D3.Scale(axis, D3.Dot(forward, axis))));
            D3 widthAxis = D3.Cross(axis, depthAxis);
            double length = D3.Length(D3.Sub(b, a));
            int n = stops != null ? stops.Count : count + 1;
            var rings = new Ring[n];
            for (int index = 0; index < n; index++)
            {
                double t = stops != null ? stops[index] : from + ((to - from) * index) / count;
                D3 center = D3.Add(D3.Add(a, D3.Scale(axis, t * length)), D3.Scale(depthAxis, offsetAt != null ? offsetAt(t) : 0));
                rings[index] = new Ring { T = t, Center = center, DepthAxis = depthAxis, WidthAxis = widthAxis, Depth = depthAt(t), Width = widthAt(t) };
            }
            return rings;
        }

        // ---- the mesh

        private sealed class Builder
        {
            // the points in doubles as lofted (the JS pushes them so; its Float32Array.from rounds them once, at the end)
            private readonly List<double> _positions = new List<double>();
            private readonly List<int> _indices = new List<int>();
            private readonly List<int> _allowed = new List<int>();
            private readonly List<int> _partStart = new List<int>();

            /// <summary>loftbody.js loft, for a skin part (colour 'skin', inflate 1, no shape, bend, uv, holes or arc).</summary>
            public void Loft(Ring[] rings, int sides, bool capStart, bool capEnd, Func<double, double, int> bones, int part)
            {
                int start = _positions.Count / 3;
                _partStart.Add(start);
                for (int ringIndex = 0; ringIndex < rings.Length; ringIndex++)
                {
                    Ring ring = rings[ringIndex];
                    for (int step = 0; step < sides; step++)
                    {
                        double angle = ((double)step / sides) * Math.PI * 2;
                        double cos = JsMath.Cos(angle), sin = JsMath.Sin(angle);
                        const double out_ = 1;
                        D3 p = D3.Add(ring.Center, D3.Add(D3.Scale(ring.DepthAxis, cos * ring.Depth * out_), D3.Scale(ring.WidthAxis, sin * ring.Width * out_)));
                        _positions.Add(p.X); _positions.Add(p.Y); _positions.Add(p.Z);
                        _allowed.Add(bones != null ? bones(ring.T, cos) : Any);
                    }
                }
                for (int row = 0; row < rings.Length - 1; row++)
                {
                    for (int step = 0; step < sides; step++)
                    {
                        int a = start + row * sides + step;
                        int b = start + row * sides + (step + 1) % sides;
                        _indices.Add(a); _indices.Add(b); _indices.Add(a + sides);
                        _indices.Add(b); _indices.Add(b + sides); _indices.Add(a + sides);
                    }
                }
                if (capStart) Cap(rings, 0, false, sides, start, bones);
                if (capEnd) Cap(rings, rings.Length - 1, true, sides, start, bones);
            }

            private void Cap(Ring[] rings, int row, bool flip, int sides, int start, Func<double, double, int> bones)
            {
                int center = _positions.Count / 3;
                D3 c = rings[row].Center;
                _positions.Add(c.X); _positions.Add(c.Y); _positions.Add(c.Z);
                _allowed.Add(bones != null ? bones(rings[row].T, 0) : Any);
                for (int step = 0; step < sides; step++)
                {
                    int a = start + row * sides + step;
                    int b = start + row * sides + (step + 1) % sides;
                    if (flip) { _indices.Add(center); _indices.Add(b); _indices.Add(a); }
                    else { _indices.Add(center); _indices.Add(a); _indices.Add(b); }
                }
            }

            public LoftMesh Finish(BoneFrame[] frames)
            {
                int count = _positions.Count / 3;
                // Float32Array.from: the points (and the points the weights are read at: the same, the skin standing off nothing) rounded once
                var loose = new float[count * 3];
                for (int i = 0; i < loose.Length; i++) loose[i] = (float)_positions[i];
                int[] indices = _indices.ToArray();
                // Smooth the skin (loftbody.js :6199; bodymesh.js relax)
                float[] positions = Relax(loose, indices, RelaxPasses, RelaxAmount);
                float[] normals = ComputeNormals(positions, indices);
                var skinIndex = new int[count * 4];
                var skinWeight = new float[count * 4];
                SkinWeights(loose, frames, _allowed, skinIndex, skinWeight);
                var parts = new int[_partStart.Count + 1];
                for (int i = 0; i < _partStart.Count; i++) parts[i] = _partStart[i];
                parts[_partStart.Count] = count;
                return new LoftMesh(count, positions, normals, indices, skinIndex, skinWeight, (BoneFrame[])frames.Clone(), parts);
            }
        }

        /// <summary>
        /// bodymesh.js relax: each vertex moved <paramref name="amount"/> of the way to the mean of its neighbours (the corners it shares a triangle
        /// with, in the order they are met: a JS Set's), <paramref name="passes"/> times; the points kept as float32 between passes.
        /// <paramref name="welds"/> (pairs [copy, original]: one point drawn twice, a texture's seam): the original takes the copy's neighbours and
        /// not the copy, and after each pass the copy is put where the original is.
        /// </summary>
        public static float[] Relax(float[] positions, int[] indices, int passes, double amount, IList<int[]> welds = null)
        {
            int count = positions.Length / 3;
            var neighbours = new List<int>[count];
            for (int i = 0; i < count; i++) neighbours[i] = new List<int>(8);
            for (int face = 0; face < indices.Length; face += 3)
            {
                int a = indices[face], b = indices[face + 1], c = indices[face + 2];
                AddOnce(neighbours[a], b); AddOnce(neighbours[a], c);
                AddOnce(neighbours[b], a); AddOnce(neighbours[b], c);
                AddOnce(neighbours[c], a); AddOnce(neighbours[c], b);
            }
            if (welds != null)
            {
                foreach (int[] weld in welds)
                {
                    List<int> copy = neighbours[weld[0]], original = neighbours[weld[1]];
                    for (int k = 0; k < copy.Count; k++) AddOnce(original, copy[k]);
                    original.Remove(weld[0]);
                }
            }
            var current = (float[])positions.Clone();
            for (int pass = 0; pass < passes; pass++)
            {
                var next = new float[current.Length];
                for (int vertex = 0; vertex < count; vertex++)
                {
                    List<int> around = neighbours[vertex];
                    for (int axis = 0; axis < 3; axis++)
                    {
                        double sum = 0;
                        for (int k = 0; k < around.Count; k++) sum += current[around[k] * 3 + axis];
                        double here = current[vertex * 3 + axis];
                        double mean = around.Count > 0 ? sum / around.Count : here;
                        next[vertex * 3 + axis] = (float)(here + (mean - here) * amount);
                    }
                }
                if (welds != null) foreach (int[] weld in welds) Array.Copy(next, weld[1] * 3, next, weld[0] * 3, 3);
                current = next;
            }
            return current;
        }

        private static void AddOnce(List<int> set, int value)
        {
            for (int i = 0; i < set.Count; i++) if (set[i] == value) return;
            set.Add(value);
        }

        /// <summary>loftbody.js computeNormals: each face's cross product summed into its corners (in float32, as the JS's Float32Array), then made unit.</summary>
        public static float[] ComputeNormals(float[] positions, int[] indices)
        {
            var normals = new float[positions.Length];
            for (int face = 0; face < indices.Length; face += 3)
            {
                int a = indices[face], b = indices[face + 1], c = indices[face + 2];
                double ax = positions[a * 3], ay = positions[a * 3 + 1], az = positions[a * 3 + 2];
                double ux = positions[b * 3] - ax, uy = positions[b * 3 + 1] - ay, uz = positions[b * 3 + 2] - az;
                double vx = positions[c * 3] - ax, vy = positions[c * 3 + 1] - ay, vz = positions[c * 3 + 2] - az;
                double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                for (int k = 0; k < 3; k++)
                {
                    int i = k == 0 ? a : k == 1 ? b : c;
                    normals[i * 3] = (float)(normals[i * 3] + nx);
                    normals[i * 3 + 1] = (float)(normals[i * 3 + 1] + ny);
                    normals[i * 3 + 2] = (float)(normals[i * 3 + 2] + nz);
                }
            }
            for (int i = 0; i < normals.Length; i += 3)
            {
                double length = JsMath.Hypot(normals[i], normals[i + 1], normals[i + 2]);
                if (length == 0 || double.IsNaN(length)) length = 1;
                normals[i] = (float)(normals[i] / length);
                normals[i + 1] = (float)(normals[i + 1] / length);
                normals[i + 2] = (float)(normals[i + 2] / length);
            }
            return normals;
        }

        /// <summary>
        /// bodymesh.js skinWeightsSteps: up to four bones a vertex, by inverse distance (to the sixth) to each bone's segment, a limb bone only
        /// on its own side (past 2 cm of the middle), only the bones the vertex is allowed (<paramref name="allowed"/>: one of the lists above).
        /// </summary>
        internal static void SkinWeights(float[] positions, BoneFrame[] frames, List<int> allowed, int[] skinIndex, float[] skinWeight)
        {
            int count = positions.Length / 3;
            var scores = new double[Rig.BoneCount];
            var order = new int[Rig.BoneCount];
            for (int vertex = 0; vertex < count; vertex++)
            {
                var p = new D3(positions[vertex * 3], positions[vertex * 3 + 1], positions[vertex * 3 + 2]);
                int side = p.Z > 0.02 ? 1 : p.Z < -0.02 ? -1 : 0;
                int[] only = Allowed[allowed[vertex]];
                for (int bone = 0; bone < Rig.BoneCount; bone++)
                {
                    if ((Rig.Side[bone] != 0 && side != 0 && Rig.Side[bone] != side) || (only != null && Array.IndexOf(only, bone) < 0))
                    {
                        scores[bone] = 0;
                        continue;
                    }
                    double d = Math.Max(0.01, SegmentDistance(p, frames[bone].Origin, frames[bone].End));
                    scores[bone] = 1 / JsMath.Pow(d, WeightPower);
                }
                // [...scores.keys()].sort((a, b) => scores[b] - scores[a]): stable, the highest first
                for (int i = 0; i < Rig.BoneCount; i++)
                {
                    int bone = i, at = i;
                    while (at > 0 && scores[order[at - 1]] - scores[bone] < 0) { order[at] = order[at - 1]; at--; }
                    order[at] = bone;
                }
                double total = 0;
                for (int slot = 0; slot < MaxInfluences; slot++) total += scores[order[slot]];
                for (int slot = 0; slot < MaxInfluences; slot++)
                {
                    skinIndex[vertex * 4 + slot] = order[slot];
                    skinWeight[vertex * 4 + slot] = (float)(scores[order[slot]] / total);
                }
            }
        }

        /// <summary>bodymesh.js segmentDistance.</summary>
        private static double SegmentDistance(in D3 p, in D3 a, in D3 b)
        {
            D3 ab = D3.Sub(b, a);
            double t = Math.Max(0, Math.Min(1, D3.Dot(D3.Sub(p, a), ab) / Math.Max(1e-9, D3.Dot(ab, ab))));
            return D3.Length(D3.Sub(p, D3.Add(a, D3.Scale(ab, t))));
        }
    }

    /// <summary>A lofted skin (<see cref="LoftBody.Build"/>), in the JS world's axes: x forward, y up, z to the man's left.</summary>
    public sealed class LoftMesh
    {
        public readonly int Vertices;
        /// <summary>xyz per vertex (float32, as the JS's Float32Array).</summary>
        public readonly float[] Positions, Normals;
        /// <summary>Three corners a triangle, wound counter-clockwise seen from outside (three.js's front).</summary>
        public readonly int[] Indices;
        /// <summary>Four bones a vertex (<see cref="Rig"/> indices, strongest first) and their weights.</summary>
        public readonly int[] SkinIndex;
        public readonly float[] SkinWeight;
        /// <summary>The bones' frames at the bind pose the skin is bound to (rig.js boneFrames of bindPoints).</summary>
        public readonly BoneFrame[] BindFrames;
        /// <summary>Where each of <see cref="LoftBody.PartNames"/> starts (and, last, the vertex count).</summary>
        public readonly int[] PartStart;

        public int Triangles => Indices.Length / 3;

        public LoftMesh(int vertices, float[] positions, float[] normals, int[] indices, int[] skinIndex, float[] skinWeight, BoneFrame[] bindFrames, int[] partStart)
        {
            Vertices = vertices;
            Positions = positions;
            Normals = normals;
            Indices = indices;
            SkinIndex = skinIndex;
            SkinWeight = skinWeight;
            BindFrames = bindFrames;
            PartStart = partStart;
        }
    }
}
