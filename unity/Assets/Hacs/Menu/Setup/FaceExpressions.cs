using System;
using System.Collections.Generic;

namespace Hacs.Menu.Setup
{
    /// <summary>One expression worked out on a head: the points it moves and by how much at its full weight (three floats a point), and the jaw's turn in it.</summary>
    public sealed class ExpressionShape
    {
        public int[] Index;
        public float[] Delta;
        /// <summary>The jaw's swing in it, radians at the full weight (how far the jaw itself has dropped is the sum of these).</summary>
        public double Swing;
    }

    /// <summary>
    /// The fight's expressions on a made face (src/facecustom/solver.js: FACE_EXPRESSIONS, compileExpressions, jawShares, lipShares, blendExpressions, gridStretch,
    /// headExpressions). A made head has its own landmarks, so its expressions are worked on its own points; the points are flat [x, y, z, ...] in unit space and the
    /// lattice is <c>rows</c> (each row's place down the atlas, 0 the crown) by <c>stride</c> columns, uvs flat.
    /// </summary>
    public static partial class FaceSolver
    {
        /// <summary>FACE_EXPRESSION_BLEND: the least a point is moved by to be kept, the weight change worth a rewrite, the gain on the written pulls, fear's open or pressed mouth share.</summary>
        public const double ExpressionLeast = 5e-4, ExpressionStill = 0.004, ExpressionGain = 1.6, FearMouth = 0.8;

        /// <summary>FACE_MOUTH: how far round the lips part (share of the way to the mouth's corner) and the parting's outline power.</summary>
        public const double MouthSpan = 1, MouthLens = 1;

        /// <summary>The mouth corner landmark's place round from the face's middle (FACE_LANDMARK_PLACES.mouthCorner).</summary>
        public const double MouthCornerU = 0.05;

        /// <summary>FACE_STRETCH: the most a stretch is taken to be (and the least, its inverse).</summary>
        public const double StretchMost = 4;

        private static BoneChange Sided(BoneChange change, char side) { change.Side = side; return change; }

        /// <summary>FACE_EXPRESSIONS, in the source's order: six whole expressions then single pulls to mix.</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, BoneChange[]>> Expressions = new[]
        {
            Shape("fury", Move("browIn", 0, -0.06, -0.025), Move("brow", 0, -0.02, 0), Move("browOut", 0, 0.012, 0), Grow("eye", 0, -0.12, 0), Move("alar", 0, 0.022, 0.028), Move("cheek", 0, 0.02, 0),
                Move("lipUpper", 0.008, 0.065, 0), Move("lipLower", 0, -0.055, 0), Move("corner", -0.005, -0.012, 0.02), Turn("jaw", 'z', -0.05, "hinge")),
            Shape("fear", Move("browIn", 0, 0.07, -0.02), Move("brow", 0, 0.04, 0), Move("browOut", 0, 0.01, 0), Grow("eye", 0, 0.4, 0.05), Move("corner", -0.02, -0.012, 0.03), Move("lipLower", 0, -0.01, 0)),
            Shape("fearOpen", Turn("jaw", 'z', -0.1, "hinge")),
            Shape("press", Move("lipUpper", -0.008, -0.012, 0), Move("lipLower", -0.008, 0.012, 0), Move("corner", -0.004, 0, 0.012)),
            Shape("jawLeft", Move("jaw", 0, 0, 0.03)),
            Shape("jawRight", Move("jaw", 0, 0, -0.03)),
            Shape("shout", Turn("jaw", 'z', -0.2, "hinge"), Move("lipUpper", 0, 0.025, 0), Move("corner", -0.01, 0, 0.02), Move("browIn", 0, -0.045, -0.02), Move("brow", 0, -0.03, 0), Move("alar", 0, 0.008, 0.018), Move("cheek", 0, 0.02, 0)),
            Shape("calm", Move("brow", 0, 0.008, 0), Grow("eye", 0, -0.08, 0), Move("corner", 0, 0.006, 0)),
            Shape("pain", Move("browIn", 0, -0.05, -0.025), Move("brow", 0, -0.015, 0), Grow("eye", 0, -0.7, 0), Move("cheek", 0.005, 0.05, 0), Move("alar", 0, 0.015, 0.015), Move("corner", -0.015, 0.02, 0.045),
                Move("lipUpper", 0, 0.075, 0), Move("lipLower", 0, -0.08, 0)),
            Shape("smirk", Sided(Move("corner", -0.005, 0.04, 0.02), 'L'), Sided(Move("cheek", 0.005, 0.02, 0), 'L'), Sided(Grow("eye", 0, -0.1, 0), 'L')),
            Shape("jawOpen", Turn("jaw", 'z', -0.2, "hinge")),
            Shape("browUp", Move("brow", 0, 0.045, 0)),
            Shape("browDown", Move("brow", 0, -0.035, 0), Move("browIn", 0, -0.02, -0.015)),
            Shape("squint", Grow("eye", 0, -0.4, 0), Move("cheek", 0, 0.015, 0)),
            Shape("smile", Move("corner", -0.01, 0.035, 0.03), Move("cheek", 0.01, 0.025, 0)),
            Shape("frown", Move("corner", 0, -0.04, 0)),
        };

        /// <summary>The two rows of the lattice the lip line lies between (latticeLipRows at the atlas's mouth row).</summary>
        public static int[] LipRows(double[] rows)
        {
            int lower = -1;
            for (int i = 0; i < rows.Length; i++) if (rows[i] >= AtlasMouthRow) { lower = i; break; }
            if (lower < 1) lower = rows.Length - 1;
            return new[] { lower - 1, lower };
        }

        /// <summary>
        /// Each point's share of the jaw's swing (jawShares): the jaw bone's own patch, parted along the lip line between the mouth's corners: above it none of the swing,
        /// below it the chin's own share, each by the lens's outline, so at the corners both come back to the patch's. Floats, as the web's Float32Array.
        /// </summary>
        public static float[] JawShares(double[] points, double[] uvs, Dictionary<string, double[]> marks, double[] rows, int stride)
        {
            FaceBone bone = Bones["jaw"];
            double[] centre = marks[bone.At];
            double Patch(double x, double y, double z)
            {
                double dx = (x - centre[0]) / bone.Reach[0], dy = (y - centre[1]) / bone.Reach[1], dz = (z - centre[2]) / bone.Reach[2];
                return Smooth(FrontBehind, FrontAhead, x) * Math.Exp(-(dx * dx + dy * dy + dz * dz));
            }
            double[] chinAt = marks["chin"];
            double chin = Patch(chinAt[0], chinAt[1], chinAt[2]);
            int upper = LipRows(rows)[0];
            double corner = MouthCornerU * MouthSpan;
            var shares = new float[points.Length / 3];
            for (int v = 0; v < shares.Length; v++)
            {
                double own = Patch(points[v * 3], points[v * 3 + 1], points[v * 3 + 2]);
                double outer = Math.Abs(uvs[v * 2] - 0.5) / corner;
                double lens = outer < 1 ? Math.Pow(1 - outer * outer, MouthLens) : 0;
                shares[v] = (float)(v / stride <= upper ? own * (1 - lens) : own + Math.Max(0, chin - own) * lens);
            }
            return shares;
        }

        /// <summary>Each point's share of each lip's own pulls (lipShares): between the corners the upper lip's pull stops at the lip line and the lower lip's begins there.</summary>
        public static void LipShares(double[] uvs, double[] rows, int stride, out float[] upperLip, out float[] lowerLip)
        {
            int upper = LipRows(rows)[0];
            double corner = MouthCornerU * MouthSpan;
            int count = uvs.Length / 2;
            upperLip = new float[count];
            lowerLip = new float[count];
            for (int v = 0; v < count; v++)
            {
                double outer = Math.Abs(uvs[v * 2] - 0.5) / corner;
                double lens = outer < 1 ? Math.Pow(1 - outer * outer, MouthLens) : 0;
                bool above = v / stride <= upper;
                upperLip[v] = (float)(above ? 1 : 1 - lens);
                lowerLip[v] = (float)(above ? 1 - lens : 1);
            }
        }

        private static bool IsJawSwing(BoneChange c) => c.Bone == "jaw" && c.Kind == 1 && c.Axis == 'z';
        private static bool IsLip(BoneChange c) => c.Bone == "lipUpper" || c.Bone == "lipLower";

        /// <summary>
        /// The expressions worked out on a head (compileExpressions): for each, the points it moves and by how much at its full weight, on <paramref name="points"/> with its
        /// landmarks <paramref name="marks"/> (derived ones included). One stroke each, no flow. <paramref name="jaw"/>: each point's share of the jaw's turn (JawShares),
        /// in place of the bone's round patch (none: the patch). <paramref name="lipUpper"/>/<paramref name="lipLower"/>: each point's share of that lip's own pulls (none: the patch).
        /// </summary>
        public static Dictionary<string, ExpressionShape> CompileExpressions(double[] points, Dictionary<string, double[]> marks, float[] jaw = null, float[] lipUpper = null, float[] lipLower = null)
        {
            var compiled = new Dictionary<string, ExpressionShape>();
            bool lips = lipUpper != null && lipLower != null;
            var by = new double[3];
            var one = new double[3];
            foreach (KeyValuePair<string, BoneChange[]> expression in Expressions)
            {
                double amount = ExpressionGain;
                var plain = new List<BoneChange>();
                var swung = new List<BoneChange>();
                var pulled = new List<BoneChange>();
                foreach (BoneChange change in expression.Value)
                {
                    if (jaw != null && IsJawSwing(change)) swung.Add(change);
                    else if (lips && IsLip(change)) pulled.Add(change);
                    else plain.Add(change);
                }
                List<Instance> instances = InstancesOf(new List<Driven> { new Driven { Changes = plain.ToArray(), Amount = amount } }, marks);
                var angles = new double[swung.Count];
                var abouts = new double[swung.Count][];
                for (int k = 0; k < swung.Count; k++)
                {
                    angles[k] = swung[k].Angle * amount;
                    abouts[k] = marks[swung[k].About ?? Bones["jaw"].At];
                }
                var pulls = new List<Instance>[pulled.Count];
                var pullShares = new float[pulled.Count][];
                for (int k = 0; k < pulled.Count; k++)
                {
                    pulls[k] = InstancesOf(new List<Driven> { new Driven { Changes = new[] { pulled[k] }, Amount = amount } }, marks);
                    pullShares[k] = pulled[k].Bone == "lipUpper" ? lipUpper : lipLower;
                }
                var index = new List<int>();
                var delta = new List<float>();
                for (int at = 0; at < points.Length; at += 3)
                {
                    by[0] = 0; by[1] = 0; by[2] = 0;
                    AddMoves(instances, points[at], points[at + 1], points[at + 2], by, 0);
                    for (int k = 0; k < angles.Length; k++)
                    {
                        double share = jaw[at / 3];
                        by[0] -= share * angles[k] * (points[at + 1] - abouts[k][1]);
                        by[1] += share * angles[k] * (points[at] - abouts[k][0]);
                    }
                    for (int k = 0; k < pulls.Length; k++)
                    {
                        double share = pullShares[k][at / 3];
                        if (share <= 0) continue;
                        one[0] = 0; one[1] = 0; one[2] = 0;
                        AddMoves(pulls[k], points[at], points[at + 1], points[at + 2], one, 0);
                        by[0] += share * one[0]; by[1] += share * one[1]; by[2] += share * one[2];
                    }
                    if (Math.Abs(by[0]) + Math.Abs(by[1]) + Math.Abs(by[2]) < ExpressionLeast) continue;
                    index.Add(at / 3);
                    delta.Add((float)by[0]); delta.Add((float)by[1]); delta.Add((float)by[2]);
                }
                double swing = 0;
                for (int k = 0; k < angles.Length; k++) swing += angles[k];
                compiled[expression.Key] = new ExpressionShape { Index = index.ToArray(), Delta = delta.ToArray(), Swing = swing };
            }
            return compiled;
        }

        /// <summary>
        /// Writes a mix of expressions into <paramref name="output"/> (three a point, the offsets from the made face; cleared first): <paramref name="weights"/> by name, 0..1;
        /// <paramref name="scale"/> the three axes' size (the skull's proportions times the head's radius). Returns whether anything is moved (blendExpressions).
        /// </summary>
        public static bool BlendExpressions(Dictionary<string, ExpressionShape> compiled, IReadOnlyDictionary<string, double> weights, float[] output, double[] scale = null)
        {
            Array.Clear(output, 0, output.Length);
            bool any = false;
            if (weights == null) return false;
            double sx = scale != null ? scale[0] : 1, sy = scale != null ? scale[1] : 1, sz = scale != null ? scale[2] : 1;
            foreach (KeyValuePair<string, double> w in weights)
            {
                if (!compiled.TryGetValue(w.Key, out ExpressionShape shape) || !(Math.Abs(w.Value) > 1e-4)) continue;
                any = true;
                for (int k = 0; k < shape.Index.Length; k++)
                {
                    int at = shape.Index[k] * 3;
                    output[at] += (float)(w.Value * shape.Delta[k * 3] * sx);
                    output[at + 1] += (float)(w.Value * shape.Delta[k * 3 + 1] * sy);
                    output[at + 2] += (float)(w.Value * shape.Delta[k * 3 + 2] * sz);
                }
            }
            return any;
        }

        /// <summary>
        /// How much each point's skin is stretched round the head and down it by the sculpt (gridStretch): flat [round, down] a point, 1 no change (the distance between its
        /// neighbours in the lattice after, over before), held within 1/4 to 4. The skin's folds are drawn by it.
        /// </summary>
        public static float[] GridStretch(double[] before, double[] after, int rowCount, int stride)
        {
            var stretch = new float[rowCount * stride * 2];
            double Span(double[] p, int a, int b)
            {
                double dx = p[a * 3] - p[b * 3], dy = p[a * 3 + 1] - p[b * 3 + 1], dz = p[a * 3 + 2] - p[b * 3 + 2];
                return Math.Sqrt(dx * dx + dy * dy + dz * dz);
            }
            float Ratio(int a, int b)
            {
                double was = Span(before, a, b);
                return (float)(was < 1e-6 ? 1 : Math.Min(StretchMost, Math.Max(1 / StretchMost, Span(after, a, b) / was)));
            }
            for (int row = 0; row < rowCount; row++)
                for (int column = 0; column < stride; column++)
                {
                    int v = row * stride + column;
                    stretch[v * 2] = Ratio(row * stride + Math.Max(0, column - 1), row * stride + Math.Min(stride - 1, column + 1));
                    stretch[v * 2 + 1] = Ratio(Math.Max(0, row - 1) * stride + column, Math.Min(rowCount - 1, row + 1) * stride + column);
                }
            return stretch;
        }
    }

    /// <summary>
    /// A made head's expressions ready to be mixed each frame (headExpressions): the compiled shapes (with the skin under the jaw following its rim), the offsets for a mix of
    /// weights, and how far the lips are parted. Pure: the head's mesh is the caller's; <see cref="Offsets"/> are three floats a point, to add to the made face.
    /// </summary>
    public sealed class FaceExpressionRig
    {
        public readonly Dictionary<string, ExpressionShape> Compiled;
        public readonly float[] Offsets;
        public readonly double LipRest;
        /// <summary>The two lip-line rows' places down the atlas.</summary>
        public readonly double[] LipPlaces;

        private readonly double[] _unit;
        private readonly double[] _scale;
        private readonly float[] _jaw;
        private readonly double[] _hinge;
        private readonly int _upperLip, _lowerLip;
        private Dictionary<string, double> _last = new Dictionary<string, double>();
        private bool _moved;

        /// <param name="unit">The head's points as drawn, flat, unit space.</param>
        /// <param name="uvs">The atlas's, flat.</param>
        /// <param name="rows">Each lattice row's place down the atlas.</param>
        /// <param name="lidRow">The lattice's rim row where the skirt under the jaw begins (rows.Length - 1: no skirt).</param>
        /// <param name="scale">The mesh's units per unit radius, three axes.</param>
        /// <param name="marks">The landmarks (compiled face's Marks), or null to read them off the points.</param>
        public FaceExpressionRig(double[] unit, double[] uvs, double[] rows, int stride, int lidRow, double[] scale = null, Dictionary<string, double[]> marks = null)
        {
            _unit = unit;
            _scale = scale ?? new[] { 1.0, 1.0, 1.0 };
            int rowCount = rows.Length;
            marks = marks ?? FaceSolver.WithDerived(FaceSolver.LandmarksOf(unit, uvs));
            _jaw = FaceSolver.JawShares(unit, uvs, marks, rows, stride);
            FaceSolver.LipShares(uvs, rows, stride, out float[] up, out float[] low);
            Compiled = FaceSolver.CompileExpressions(unit, marks, _jaw, up, low);
            if (lidRow < rowCount - 1) FollowSkirt(Compiled, rows, stride, rowCount, lidRow);
            Offsets = new float[unit.Length];
            int[] lipRows = FaceSolver.LipRows(rows);
            LipPlaces = new[] { rows[lipRows[0]], rows[lipRows[1]] };
            _upperLip = lipRows[0] * stride + (stride - 1) / 2;
            _lowerLip = lipRows[1] * stride + (stride - 1) / 2;
            _hinge = marks["hinge"];
            LipRest = Math.Max(1e-9, LipSpan(false));
        }

        /// <summary>The skin under the jaw follows its rim, less by the row down to its landing on the neck, which stays.</summary>
        private static void FollowSkirt(Dictionary<string, ExpressionShape> compiled, double[] rows, int stride, int rowCount, int lidRow)
        {
            foreach (ExpressionShape shape in compiled.Values)
            {
                var rim = new Dictionary<int, int>();
                var kept = new List<int>();
                var delta = new List<float>();
                for (int k = 0; k < shape.Index.Length; k++)
                {
                    int vertex = shape.Index[k];
                    if (vertex / stride == lidRow) rim[vertex % stride] = k;
                }
                for (int k = 0; k < shape.Index.Length; k++)
                {
                    if (shape.Index[k] / stride > lidRow) continue;
                    kept.Add(shape.Index[k]);
                    delta.Add(shape.Delta[k * 3]); delta.Add(shape.Delta[k * 3 + 1]); delta.Add(shape.Delta[k * 3 + 2]);
                }
                var columns = new List<int>(rim.Keys);
                for (int row = lidRow + 1; row < rowCount; row++)
                {
                    double share = 1 - (rows[row] - rows[lidRow]) / (rows[rowCount - 1] - rows[lidRow]);
                    // (a Map keeps the order its columns were first set; a C# Dictionary with no removals does too)
                    foreach (int column in columns)
                    {
                        int k = rim[column];
                        kept.Add(row * stride + column);
                        delta.Add((float)(shape.Delta[k * 3] * share)); delta.Add((float)(shape.Delta[k * 3 + 1] * share)); delta.Add((float)(shape.Delta[k * 3 + 2] * share));
                    }
                }
                shape.Index = kept.ToArray();
                shape.Delta = delta.ToArray();
            }
        }

        /// <summary>
        /// The weights a call means (the names there are, as numbers, held to 0..1) with fear's mouth added: parted (<paramref name="fearParts"/> true or null) or pressed (false).
        /// </summary>
        public Dictionary<string, double> Wanted(IReadOnlyDictionary<string, double> weights, bool? fearParts = null)
        {
            var wanted = new Dictionary<string, double>();
            if (weights != null)
                foreach (KeyValuePair<string, double> w in weights)
                    if (Compiled.ContainsKey(w.Key) && FaceJs.Finite(w.Value)) wanted[w.Key] = Math.Min(1, Math.Max(0, w.Value));
            if (wanted.TryGetValue("fear", out double fear) && fear != 0)
            {
                string mouth = fearParts == false ? "press" : "fearOpen";
                wanted.TryGetValue(mouth, out double have);
                wanted[mouth] = Math.Min(1, have + FaceSolver.FearMouth * fear);
            }
            return wanted;
        }

        /// <summary>Mix these weights into <see cref="Offsets"/>. Returns whether the offsets were written (false: the weights are the last ones, within a hair).</summary>
        public bool Set(IReadOnlyDictionary<string, double> weights, bool? fearParts = null)
        {
            Dictionary<string, double> wanted = Wanted(weights, fearParts);
            bool changed = false;
            foreach (KeyValuePair<string, double> w in wanted)
            {
                _last.TryGetValue(w.Key, out double was);
                if (Math.Abs(w.Value - was) > FaceSolver.ExpressionStill) changed = true;
            }
            foreach (KeyValuePair<string, double> w in _last) if (!wanted.ContainsKey(w.Key) && Math.Abs(w.Value) > FaceSolver.ExpressionStill) changed = true;
            if (!changed) return false;
            _last = wanted;
            bool any = FaceSolver.BlendExpressions(Compiled, _last, Offsets, _scale);
            bool wrote = any || _moved;
            _moved = any;
            return wrote;
        }

        private double LipSpan(bool withOffsets)
        {
            double sum = 0;
            for (int axis = 0; axis < 3; axis++)
            {
                double d = (_unit[_lowerLip * 3 + axis] - _unit[_upperLip * 3 + axis]) * _scale[axis];
                if (withOffsets) d += Offsets[_lowerLip * 3 + axis] - Offsets[_upperLip * 3 + axis];
                sum += d * d;
            }
            return Math.Sqrt(sum);
        }

        /// <summary>How far the lips are parted at the middle now (mesh units, over the lip line's strip's own height at rest).</summary>
        public double Parted() => _moved ? Math.Max(0, LipSpan(true) - LipRest) : 0;

        /// <summary>That parting and whose it is: the jaw's drop, the upper lip raised off the teeth, the lower lip drawn down off them (the mouth's inside is drawn by them).</summary>
        public void Mouth(out double parted, out double jaw, out double upper, out double lower)
        {
            double swing = 0;
            foreach (KeyValuePair<string, double> w in _last) if (Compiled.TryGetValue(w.Key, out ExpressionShape shape)) swing += w.Value * shape.Swing;
            double jawReach = _jaw[_lowerLip] * Math.Abs(_unit[_lowerLip * 3] - _hinge[0]) * _scale[1];
            parted = Parted();
            jaw = _moved ? Math.Abs(swing) * jawReach : 0;
            upper = _moved ? Math.Max(0, Offsets[_upperLip * 3 + 1]) : 0;
            lower = _moved ? Math.Max(0, -Offsets[_lowerLip * 3 + 1] - jaw) : 0;
        }
    }
}
