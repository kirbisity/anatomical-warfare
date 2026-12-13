using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// A head model as the expressions read it (headlattice.js buildLatticeHead's `unit`, `uvs` and `grid`): the points in unit space (x forward, y up, z to the
    /// fighter's left, the head's radius 1, the skull's proportions taken out), as the JS gives them to <c>headExpressions</c>: a Float32Array of three a point.
    /// </summary>
    public sealed class FaceHeadModel
    {
        /// <summary>Points, flat x y z, float32 as solver.js makes them (<c>new Float32Array(head.unit.length * 3)</c>).</summary>
        public float[] Unit;
        /// <summary>Texture coordinates, flat u v (doubles in the JS): the atlas's, u 0.5 the face's middle, v 1 the crown.</summary>
        public double[] Uvs;
        /// <summary>The lattice's rows (the atlas's row of each), its width, and the row its lid begins at.</summary>
        public int RowCount, Stride, LidRow;
        public double[] Rows;
        public int Count => Unit.Length / 3;
    }

    /// <summary>One expression's compiled form (solver.js compileExpressions): the points it moves and by how much at the full weight, and the jaw's turn in it.</summary>
    public sealed class CompiledShape
    {
        public uint[] Index;
        public float[] Delta;
        public double Swing;
    }

    /// <summary>Each point's share of each lip's own pull (solver.js lipShares).</summary>
    public sealed class LipShares
    {
        public float[] Upper, Lower;
    }

    /// <summary>
    /// facecustom/solver.js's expression solver, on plain arrays: <c>faceLandmarks</c>, <c>headMarks</c>, <c>jawShares</c>, <c>lipShares</c>, <c>compileExpressions</c>
    /// and <c>blendExpressions</c>, in the source's order of operations, doubles where the JS has numbers and float where it has a Float32Array. A head's landmarks
    /// are a name to three numbers (the derived ones too).
    /// </summary>
    public static class FaceSolver
    {
        private static double FlowSmooth(double low, double high, double x)
        {
            double t = Math.Min(1, Math.Max(0, (x - low) / (high - low)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>solver.js faceLandmarks: a head's landmarks from its points, the left side's (z >= 0).</summary>
        public static Dictionary<string, double[]> FaceLandmarks(float[] points, double[] uvs)
        {
            var marks = new Dictionary<string, double[]>();
            int count = uvs.Length / 2;
            for (int p = 0; p < FaceTables.PlaceNames.Length; p++)
            {
                double du = FaceTables.PlaceDu[p], row = FaceTables.PlaceRow[p];
                int best = 0;
                double least = double.PositiveInfinity;
                for (int vertex = 0; vertex < count; vertex++)
                {
                    double a = 2 * (uvs[vertex * 2] - 0.5 - du);
                    double b = uvs[vertex * 2 + 1] - (1 - row);
                    double miss = a * a + b * b;
                    if (miss < least) { best = vertex; least = miss; }
                }
                marks[FaceTables.PlaceNames[p]] = new double[] { points[best * 3], points[best * 3 + 1], du == 0 ? 0 : Math.Abs(points[best * 3 + 2]) };
            }
            // (The nose's tip is the point of the middle line that stands furthest forward between the eyes and the mouth.)
            double[] tip = marks["noseTip"];
            for (int vertex = 0; vertex < count; vertex++)
            {
                double row = 1 - uvs[vertex * 2 + 1];
                if (Math.Abs(uvs[vertex * 2] - 0.5) > 1e-4 || row < FaceTables.AtlasEyeRow || row > FaceTables.AtlasMouthRow - 0.04) continue;
                if (points[vertex * 3] > tip[0]) tip = new double[] { points[vertex * 3], points[vertex * 3 + 1], 0 };
            }
            marks["noseTip"] = tip;
            return marks;
        }

        private static double[] Mid(double[] a, double[] b, double share) => new[] { a[0] + (b[0] - a[0]) * share, a[1] + (b[1] - a[1]) * share, a[2] + (b[2] - a[2]) * share };

        /// <summary>solver.js derivedMarks: the landmarks made of others (the bridge's middle, the nose's, the jaw's hinge and its middle), added to <paramref name="marks"/>.</summary>
        public static void AddDerivedMarks(Dictionary<string, double[]> marks)
        {
            double[] nasion = marks["nasion"], noseTip = marks["noseTip"], subnasale = marks["subnasale"], alar = marks["alar"], jawCorner = marks["jawCorner"], cheekbone = marks["cheekbone"], chin = marks["chin"];
            marks["bridge"] = Mid(nasion, noseTip, 0.45);
            marks["noseMid"] = Mid(nasion, subnasale, 0.6);
            marks["noseRoot"] = new[] { alar[0] - 0.05, alar[1], 0 };
            marks["hinge"] = new[] { jawCorner[0] - 0.05, cheekbone[1] - 0.05, 0 };
            marks["jawMid"] = new[] { chin[0] - 0.3, chin[1] + 0.12, 0 };
        }

        /// <summary>solver.js headMarks: a head's own landmarks for its expressions, read off its points by the atlas's places, with the derived ones.</summary>
        public static Dictionary<string, double[]> HeadMarks(FaceHeadModel head)
        {
            Dictionary<string, double[]> marks = FaceLandmarks(head.Unit, head.Uvs);
            AddDerivedMarks(marks);
            return marks;
        }

        /// <summary>latticeLipRows (headlattice.js) at the atlas's lip line: the two rows the lip line lies between.</summary>
        public static void LipRows(double[] rows, out int upper, out int lower)
        {
            lower = -1;
            for (int i = 0; i < rows.Length; i++) if (rows[i] >= FaceTables.AtlasMouthRow) { lower = i; break; }
            if (lower < 1) lower = rows.Length - 1;
            upper = lower - 1;
        }

        /// <summary>solver.js jawShares: each point's share of the jaw's swing (Float32Array a point).</summary>
        public static float[] JawShares(float[] points, double[] uvs, Dictionary<string, double[]> marks, double[] rows, int stride)
        {
            FaceBone bone = FaceTables.Bones[FaceTables.JawBone];
            double[] centre = marks[bone.At];
            double Patch(double x, double y, double z)
            {
                double dx = (x - centre[0]) / bone.Reach[0], dy = (y - centre[1]) / bone.Reach[1], dz = (z - centre[2]) / bone.Reach[2];
                return FlowSmooth(FaceTables.FlowFront0, FaceTables.FlowFront1, x) * JsMath.Exp(-(dx * dx + dy * dy + dz * dz));
            }
            double[] chinAt = marks["chin"];
            double chin = Patch(chinAt[0], chinAt[1], chinAt[2]);
            LipRows(rows, out int upper, out _);
            double corner = FaceTables.PlaceDu[Array.IndexOf(FaceTables.PlaceNames, "mouthCorner")] * FaceTables.MouthSpan;
            var shares = new float[points.Length / 3];
            for (int vertex = 0; vertex < shares.Length; vertex++)
            {
                double own = Patch(points[vertex * 3], points[vertex * 3 + 1], points[vertex * 3 + 2]);
                double outer = Math.Abs(uvs[vertex * 2] - 0.5) / corner;
                double lens = outer < 1 ? JsMath.Pow(1 - outer * outer, FaceTables.MouthLens) : 0;
                shares[vertex] = (float)(vertex / stride <= upper ? own * (1 - lens) : own + Math.Max(0, chin - own) * lens);
            }
            return shares;
        }

        /// <summary>solver.js lipShares: each point's share of each lip's own pulls.</summary>
        public static LipShares LipSharesOf(double[] uvs, double[] rows, int stride)
        {
            LipRows(rows, out int upper, out _);
            double corner = FaceTables.PlaceDu[Array.IndexOf(FaceTables.PlaceNames, "mouthCorner")] * FaceTables.MouthSpan;
            int count = uvs.Length / 2;
            var shares = new LipShares { Upper = new float[count], Lower = new float[count] };
            for (int vertex = 0; vertex < count; vertex++)
            {
                double outer = Math.Abs(uvs[vertex * 2] - 0.5) / corner;
                double lens = outer < 1 ? JsMath.Pow(1 - outer * outer, FaceTables.MouthLens) : 0;
                bool above = vertex / stride <= upper;
                shares.Upper[vertex] = (float)(above ? 1 : 1 - lens);
                shares.Lower[vertex] = (float)(above ? 1 - lens : 1);
            }
            return shares;
        }

        // ---- the bones' instances (solver.js boneInstance, instancesOf, addMoves)

        private struct Instance
        {
            public double Cx, Cy, Cz, Ix, Iy, Iz, Px, Py, Pz, A, B, C;
            public bool Mirror;
            public int Kind, Axis;
        }

        private static Instance BoneInstance(FaceChange change, double amount, Dictionary<string, double[]> marks, bool mirror)
        {
            FaceBone bone = FaceTables.Bones[change.Bone];
            double[] centre = marks[bone.At];
            double[] about = change.About != null ? marks[change.About] : centre;
            var instance = new Instance
            {
                Cx = centre[0], Cy = centre[1], Cz = centre[2],
                Ix = 1 / bone.Reach[0], Iy = 1 / bone.Reach[1], Iz = 1 / bone.Reach[2],
                Px = about[0], Py = about[1], Pz = change.About != null ? about[2] : centre[2],
                Mirror = mirror,
                Kind = change.Kind == FaceChangeKind.Move ? 0 : change.Kind == FaceChangeKind.Turn ? 1 : 2,
            };
            if (change.Kind == FaceChangeKind.Turn)
            {
                instance.Axis = change.Axis == 2 ? 2 : 0;
                instance.A = (change.Axis == 2 ? 1 : -1) * change.Angle * amount;
            }
            else
            {
                instance.A = change.A * amount;
                instance.B = change.B * amount;
                instance.C = change.C * amount;
            }
            return instance;
        }

        private static void AddInstances(List<Instance> list, FaceChange change, double amount, Dictionary<string, double[]> marks)
        {
            FaceBone bone = FaceTables.Bones[change.Bone];
            if (!bone.Paired) list.Add(BoneInstance(change, amount, marks, false));
            else
            {
                if (change.Side != 2) list.Add(BoneInstance(change, amount, marks, false));
                if (change.Side != 1) list.Add(BoneInstance(change, amount, marks, true));
            }
        }

        /// <summary>solver.js addMoves: add to <paramref name="outv"/> what a list of instances moves the point (x, y, z) by.</summary>
        private static void AddMoves(List<Instance> instances, double x, double y, double z, double[] outv)
        {
            double front = FlowSmooth(FaceTables.FlowFront0, FaceTables.FlowFront1, x);
            if (front <= 0) return;
            double mx = 0, my = 0, mz = 0;
            for (int index = 0; index < instances.Count; index++)
            {
                Instance bone = instances[index];
                double sz = bone.Mirror ? -z : z;
                double dx = (x - bone.Cx) * bone.Ix;
                double dy = (y - bone.Cy) * bone.Iy;
                double dz = (sz - bone.Cz) * bone.Iz;
                double far = dx * dx + dy * dy + dz * dz;
                if (far > FaceTables.FlowCut) continue;
                double weight = JsMath.Exp(-far);
                double vx, vy, vz;
                if (bone.Kind == 0) { vx = bone.A; vy = bone.B; vz = bone.C; }
                else if (bone.Kind == 1)
                {
                    if (bone.Axis == 2) { vx = -bone.A * (y - bone.Py); vy = bone.A * (x - bone.Px); vz = 0; }
                    else { vx = 0; vy = -bone.A * (sz - bone.Pz); vz = bone.A * (y - bone.Py); }
                }
                else { vx = bone.A * (x - bone.Px); vy = bone.B * (y - bone.Py); vz = bone.C * (sz - bone.Pz); }
                mx += weight * vx;
                my += weight * vy;
                mz += weight * (bone.Mirror ? -vz : vz);
            }
            outv[0] += front * mx;
            outv[1] += front * my;
            outv[2] += front * mz;
        }

        /// <summary>
        /// solver.js compileExpressions: every expression (<see cref="FaceTables.Shapes"/> order) as the points it moves at its full weight, on <paramref name="points"/>
        /// (flat, unit space) with its landmarks <paramref name="marks"/> (headMarks, or the sculptor's). <paramref name="jaw"/>: each point's share of the jaw's turn
        /// (JawShares), in place of the bone's own round patch; null, the patch. <paramref name="lips"/>: each lip's own share (LipSharesOf); null, each lip's patch as it is.
        /// </summary>
        public static CompiledShape[] CompileExpressions(float[] points, Dictionary<string, double[]> marks, float[] jaw, LipShares lips) =>
            CompileShapes(FaceTables.ShapeChanges, points, marks, jaw, lips);

        /// <summary>
        /// <see cref="CompileExpressions"/> for any list of shapes (each its bone changes): the page's (<see cref="FaceTables.ShapeChanges"/>), or (lane 2) a shape's
        /// parts (<see cref="FaceTables.PartChanges"/>), compiled the same way so that a part's share can be drawn at its own strength.
        /// </summary>
        public static CompiledShape[] CompileShapes(FaceChange[][] shapes, float[] points, Dictionary<string, double[]> marks, float[] jaw, LipShares lips)
        {
            var compiled = new CompiledShape[shapes.Length];
            var by = new double[3];
            var one = new double[3];
            double amount = FaceTables.BlendGain;
            int jawBone = FaceTables.JawBone;
            var index = new List<uint>();
            var delta = new List<float>();
            for (int s = 0; s < compiled.Length; s++)
            {
                FaceChange[] changes = shapes[s];
                var plain = new List<Instance>();
                var swung = new List<(double angle, double[] about)>();
                var pulled = new List<(List<Instance> instances, float[] share)>();
                foreach (FaceChange change in changes)
                {
                    bool swings = jaw != null && change.Bone == jawBone && change.Kind == FaceChangeKind.Turn && change.Axis == 2;
                    bool lip = lips != null && (FaceTables.Bones[change.Bone].Name == "lipUpper" || FaceTables.Bones[change.Bone].Name == "lipLower");
                    if (swings) swung.Add((change.Angle * amount, marks[change.About ?? FaceTables.Bones[jawBone].At]));
                    else if (lip)
                    {
                        var own = new List<Instance>();
                        AddInstances(own, change, amount, marks);
                        pulled.Add((own, FaceTables.Bones[change.Bone].Name == "lipUpper" ? lips.Upper : lips.Lower));
                    }
                    else AddInstances(plain, change, amount, marks);
                }
                index.Clear();
                delta.Clear();
                double swingSum = 0;
                foreach (var swing in swung) swingSum += swing.angle;
                for (int at = 0; at < points.Length; at += 3)
                {
                    by[0] = 0; by[1] = 0; by[2] = 0;
                    AddMoves(plain, points[at], points[at + 1], points[at + 2], by);
                    foreach (var swing in swung)
                    {
                        double share = jaw[at / 3];
                        by[0] -= share * swing.angle * (points[at + 1] - swing.about[1]);
                        by[1] += share * swing.angle * (points[at] - swing.about[0]);
                    }
                    foreach (var pull in pulled)
                    {
                        double share = pull.share[at / 3];
                        if (share <= 0) continue;
                        one[0] = 0; one[1] = 0; one[2] = 0;
                        AddMoves(pull.instances, points[at], points[at + 1], points[at + 2], one);
                        by[0] += share * one[0]; by[1] += share * one[1]; by[2] += share * one[2];
                    }
                    if (Math.Abs(by[0]) + Math.Abs(by[1]) + Math.Abs(by[2]) < FaceTables.BlendLeast) continue;
                    index.Add((uint)(at / 3));
                    delta.Add((float)by[0]); delta.Add((float)by[1]); delta.Add((float)by[2]);
                }
                compiled[s] = new CompiledShape { Index = index.ToArray(), Delta = delta.ToArray(), Swing = swingSum };
            }
            return compiled;
        }

        /// <summary>
        /// solver.js blendExpressions for weights given as shape ids and weights, in the order the JS object holds them (the order the sums are made in): clears
        /// <paramref name="outv"/>, writes the mix (three numbers a point: the offsets from the made face), and says whether anything is moved.
        /// </summary>
        public static bool Blend(CompiledShape[] compiled, int[] shapes, double[] weights, int count, float[] outv, double sx, double sy, double sz)
        {
            Array.Clear(outv, 0, outv.Length);
            bool any = false;
            for (int n = 0; n < count; n++)
            {
                int shape = shapes[n];
                double weight = weights[n];
                if (shape < 0 || !(Math.Abs(weight) > 1e-4)) continue;
                any = true;
                uint[] index = compiled[shape].Index;
                float[] delta = compiled[shape].Delta;
                for (int k = 0; k < index.Length; k++)
                {
                    int at = (int)index[k] * 3;
                    outv[at] = (float)(outv[at] + weight * delta[k * 3] * sx);
                    outv[at + 1] = (float)(outv[at + 1] + weight * delta[k * 3 + 1] * sy);
                    outv[at + 2] = (float)(outv[at + 2] + weight * delta[k * 3 + 2] * sz);
                }
            }
            return any;
        }
    }
}
