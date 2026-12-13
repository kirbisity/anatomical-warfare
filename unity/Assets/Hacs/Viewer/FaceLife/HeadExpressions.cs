using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>How far the lips are parted, and whose it is (solver.js headExpressions mouth()): the mesh's units.</summary>
    public struct FaceMouth
    {
        public double Parted, Jaw, Upper, Lower, Rest;
        /// <summary>(lane 2) The war cry's weight (<see cref="HeadExpressions.SlotShoutCry"/>): the shader draws its opening wide and square.</summary>
        public double Cry;
    }

    /// <summary>
    /// A head's expressions, ready to be mixed each frame (solver.js headExpressions): the compiled shapes on this head (the skin under the jaw following its rim),
    /// <see cref="Offsets"/> (three a point, the mesh's units: face.js writes them to <c>skull.extra</c>), <see cref="Set"/>, <see cref="Parted"/> and <see cref="Mouth"/>.
    /// Built once a head (it is the cost of a few shapes over the head's points); Set and the reads allocate nothing.
    /// <para>The weights are the ones main.js and face.js setExpression hand it: the ten channels in their order, the rig's three (jawOpen, browDown, browUp: face.js
    /// <c>rigged</c>, zero for a head that is not live) and whether his fear parts his mouth. The sums are made in the order the JS object holds them
    /// (channels, the rig's three, then fear's mouth), as the offsets are float32 and a different order is a different rounding.</para>
    /// </summary>
    public sealed class HeadExpressions
    {
        /// <summary>The slots of Set's weights after the ten channels.</summary>
        public const int SlotJawOpen = 10, SlotBrowDown = 11, SlotBrowUp = 12, SlotFearMouth = 13;
        /// <summary>
        /// (lane 2) The part slots (<see cref="FaceTables.PartChanges"/>): fury's lips, pain's lips, fear's inner brow. Each weighs what its part is drawn more or less
        /// than its shape's own weight draws it (between -1 and 1); zero, as the page has them, they add nothing.
        /// </summary>
        public const int SlotFuryLips = 14, SlotPainLips = 15, SlotFearBrowIn = 16;
        /// <summary>(lane 2, owner 2026-12-13) The war cry over the shout (<see cref="FaceTables.ShoutCry"/>), 0 to 1: zero, as the page has it, it adds nothing.</summary>
        public const int SlotShoutCry = 17, Slots = 18;

        private static readonly int[] SlotShape;

        static HeadExpressions()
        {
            SlotShape = new int[Slots];
            for (int i = 0; i < 10; i++) SlotShape[i] = FaceTables.ShapeIndex(FaceTables.Channels[i]);
            SlotShape[SlotJawOpen] = FaceTables.JawOpen;
            SlotShape[SlotBrowDown] = FaceTables.BrowDown;
            SlotShape[SlotBrowUp] = FaceTables.BrowUp;
            SlotShape[SlotFearMouth] = FaceTables.FearOpen;
            for (int p = 0; p < FaceTables.PartChanges.Length; p++) SlotShape[SlotFuryLips + p] = FaceTables.Shapes.Length + p;
        }

        public readonly CompiledShape[] Compiled;
        /// <summary>The page's shapes, then the parts (the blend's list: <see cref="SlotShape"/> indexes it).</summary>
        private readonly CompiledShape[] _all;
        public readonly float[] Offsets;
        /// <summary>The lip line's strip's height at rest (the mesh's units), and the atlas's rows of its two rows.</summary>
        public readonly double LipRest;
        public readonly double[] Lips;

        private readonly float[] _unit;
        private readonly double[] _scale;
        private readonly int _upperLip, _lowerLip;
        private readonly double _jawReach;
        private readonly double[] _last = new double[Slots];
        private readonly double[] _wanted = new double[Slots];
        private bool _moved;

        /// <summary>
        /// The head's expressions. <paramref name="scale"/>: the mesh's units per unit radius, three axes (the skull's proportions times the head's radius).
        /// <paramref name="marks"/>: the head's landmarks as a sculptor left them (solver.js `head.sculpted?.marks`), or null: read off its own points (headMarks).
        /// </summary>
        public HeadExpressions(FaceHeadModel head, double[] scale, Dictionary<string, double[]> marks = null)
        {
            _unit = head.Unit;
            _scale = new[] { scale[0], scale[1], scale[2] };
            marks ??= FaceSolver.HeadMarks(head);
            float[] jaw = FaceSolver.JawShares(head.Unit, head.Uvs, marks, head.Rows, head.Stride);
            LipShares lipShares = FaceSolver.LipSharesOf(head.Uvs, head.Rows, head.Stride);
            Compiled = FaceSolver.CompileExpressions(head.Unit, marks, jaw, lipShares);
            CompiledShape[] parts = FaceSolver.CompileShapes(FaceTables.PartChanges, head.Unit, marks, jaw, lipShares);
            _all = new CompiledShape[Compiled.Length + parts.Length];
            Compiled.CopyTo(_all, 0);
            parts.CopyTo(_all, Compiled.Length);
            int rowCount = head.RowCount, stride = head.Stride, lidRow = head.LidRow;
            double[] rows = head.Rows;
            if (lidRow < rowCount - 1)
            {
                // (The skin under the jaw follows its rim, less by the row down to its landing on the neck, which stays.)
                foreach (CompiledShape shape in _all)
                {
                    var rim = new List<KeyValuePair<int, int>>();
                    for (int k = 0; k < shape.Index.Length; k++) if ((int)shape.Index[k] / stride == lidRow) rim.Add(new KeyValuePair<int, int>((int)shape.Index[k] % stride, k));
                    var index = new List<uint>();
                    var delta = new List<float>();
                    for (int k = 0; k < shape.Index.Length; k++)
                    {
                        if ((int)shape.Index[k] / stride > lidRow) continue;
                        index.Add(shape.Index[k]);
                        delta.Add(shape.Delta[k * 3]); delta.Add(shape.Delta[k * 3 + 1]); delta.Add(shape.Delta[k * 3 + 2]);
                    }
                    for (int row = lidRow + 1; row < rowCount; row++)
                    {
                        double share = 1 - (rows[row] - rows[lidRow]) / (rows[rowCount - 1] - rows[lidRow]);
                        foreach (KeyValuePair<int, int> entry in rim)
                        {
                            int k = entry.Value;
                            index.Add((uint)(row * stride + entry.Key));
                            delta.Add((float)(shape.Delta[k * 3] * share)); delta.Add((float)(shape.Delta[k * 3 + 1] * share)); delta.Add((float)(shape.Delta[k * 3 + 2] * share));
                        }
                    }
                    shape.Index = index.ToArray();
                    shape.Delta = delta.ToArray();
                }
            }
            Offsets = new float[head.Unit.Length];
            FaceSolver.LipRows(rows, out int upper, out int lower);
            Lips = new[] { rows[upper], rows[lower] };
            _upperLip = upper * stride + (stride - 1) / 2;
            _lowerLip = lower * stride + (stride - 1) / 2;
            LipRest = Math.Max(1e-9, LipSpan(false));
            _jawReach = jaw[_lowerLip] * Math.Abs(head.Unit[_lowerLip * 3] - marks["hinge"][0]) * _scale[1];
        }

        private double LipSpan(bool extra)
        {
            double a = 0, b = 0, c = 0;
            for (int axis = 0; axis < 3; axis++)
            {
                double v = ((double)_unit[_lowerLip * 3 + axis] - _unit[_upperLip * 3 + axis]) * _scale[axis] + (extra ? (double)Offsets[_lowerLip * 3 + axis] - Offsets[_upperLip * 3 + axis] : 0);
                if (axis == 0) a = v; else if (axis == 1) b = v; else c = v;
            }
            return JsMath.Hypot(a, b, c);
        }

        /// <summary>How far the lips are parted at the middle now (the mesh's units, over the lip line's strip's own height at rest).</summary>
        public double Parted() => _moved ? Math.Max(0, LipSpan(true) - LipRest) : 0;

        /// <summary>The parting and whose it is: the jaw's own drop, the upper lip raised off the teeth, the lower lip drawn down off them.</summary>
        public FaceMouth Mouth()
        {
            double swing = 0;
            for (int slot = 0; slot < Slots; slot++) if (SlotShape[slot] >= 0) swing += _last[slot] * _all[SlotShape[slot]].Swing;
            var mouth = new FaceMouth { Parted = Parted(), Rest = LipRest, Cry = _moved ? _last[SlotShoutCry] : 0 };
            mouth.Jaw = _moved ? Math.Abs(swing) * _jawReach : 0;
            mouth.Upper = _moved ? Math.Max(0, Offsets[_upperLip * 3 + 1]) : 0;
            mouth.Lower = _moved ? Math.Max(0, -(double)Offsets[_lowerLip * 3 + 1] - mouth.Jaw) : 0;
            return mouth;
        }

        /// <summary>
        /// solver.js set: mix the weights into <see cref="Offsets"/>. <paramref name="weights"/>: the ten channels (<see cref="FaceTables.Channels"/> order), then jawOpen,
        /// browDown and browUp (face.js's rig on the skin: zero where the head is not live). Returns whether the offsets were written (a weight that has changed by under
        /// FACE_EXPRESSION_BLEND.still since the last is not written again).
        /// </summary>
        public bool Set(double[] weights, bool fearParts)
        {
            double[] wanted = _wanted;
            for (int slot = 0; slot < SlotFearMouth; slot++)
            {
                double w = weights[slot];
                wanted[slot] = double.IsNaN(w) || double.IsInfinity(w) ? 0 : Math.Min(1, Math.Max(0, w));
            }
            wanted[SlotFearMouth] = 0;
            for (int slot = SlotFuryLips; slot < Slots; slot++)
            {
                double w = weights.Length > slot ? weights[slot] : 0;
                wanted[slot] = double.IsNaN(w) || double.IsInfinity(w) ? 0 : Math.Min(1, Math.Max(-1, w));
            }
            if (wanted[1] != 0)
            {
                // (Fear's mouth: parted, or pressed.)
                int mouth = fearParts ? SlotFearMouth : 6;
                wanted[mouth] = Math.Min(1, wanted[mouth] + FaceTables.BlendFearMouth * wanted[1]);
            }
            bool changed = false;
            for (int slot = 0; slot < Slots; slot++) if (Math.Abs(wanted[slot] - _last[slot]) > FaceTables.BlendStill) changed = true;
            if (!changed) return false;
            Array.Copy(wanted, _last, Slots);
            bool any = FaceSolver.Blend(_all, SlotShape, _last, Slots, Offsets, _scale[0], _scale[1], _scale[2]);
            bool wrote = any || _moved;
            _moved = any;
            return wrote;
        }
    }
}
