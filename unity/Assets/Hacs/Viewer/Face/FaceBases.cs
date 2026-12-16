using System;

namespace Hacs.Viewer
{
    /// <summary>What the head builder needs for a photo cast (facebases.js shapeForCast): his set's shares of the base heads (over <see cref="FaceData.Bases"/>), the face whose own head it adds, and the base whose relief map the head wears.</summary>
    public struct HeadShape
    {
        public string Set;
        public double[] Weights;
        public string Residual;
        public string Relief;
    }

    /// <summary>src/facebases.js (the base heads and who is how much of each) and src/faceheads.js (each reference face's own head over its set's mix).</summary>
    public static class FaceBases
    {
        /// <summary>wholeBaseWeights: shares of the bases made whole (none below zero, summing to one; even for none that count). <paramref name="given"/> over the data's bases, or null.</summary>
        public static double[] Whole(FaceData data, double[] given)
        {
            int n = data.Bases.Length;
            var shares = new double[n];
            double total = 0;
            for (int k = 0; k < n; k++)
            {
                double v = given != null ? given[k] : 0;
                shares[k] = Math.Max(0, double.IsNaN(v) ? 0 : v);
            }
            for (int k = 0; k < n; k++) total += shares[k];
            var result = new double[n];
            for (int k = 0; k < n; k++) result[k] = total > 1e-9 ? shares[k] / total : 1.0 / n;
            return result;
        }

        /// <summary>baseWeightsFor: a set's shares of the bases for a sex (even for a set there is not).</summary>
        public static double[] WeightsFor(FaceData data, string setId, bool female)
        {
            data.SetWeights.TryGetValue(setId ?? "", out double[][] sets);
            return Whole(data, sets?[female ? 1 : 0]);
        }

        /// <summary>leadingBase: the base a mix is most of (the first of equals).</summary>
        public static string Leading(FaceData data, double[] weights)
        {
            int best = 0;
            for (int k = 0; k < data.Bases.Length; k++) if (weights[k] > weights[best]) best = k;
            return data.Bases[best];
        }

        /// <summary>shapeForCast for a cast of a set, a face and a sex (a set the data has: the path of every dealt cast).</summary>
        public static HeadShape ShapeForCast(FaceData data, string set, string faceId, bool female)
        {
            double[] weights = WeightsFor(data, set, female);
            bool known = set != null && data.SetWeights.ContainsKey(set);
            return new HeadShape { Set = known ? set : null, Weights = weights, Residual = known ? faceId : null, Relief = Leading(data, weights) };
        }

        /// <summary>faceHeadResidual: a reference face's residual over the half lattice (rows x columns x 3, head radii), float32 as the JS's Float32Array; null for an id that has none.</summary>
        public static float[] Residual(FaceData data, string faceId) => Residual(data, faceId, null);

        /// <summary>(w4r) <see cref="Residual(FaceData, string)"/> into a scratch's array (cleared first: it is summed), or a new one.</summary>
        internal static float[] Residual(FaceData data, string faceId, HeadLattice.Scratch ws)
        {
            if (faceId == null || !data.HeadCoefficients.TryGetValue(faceId, out double[] coefficients)) return null;
            int size = data.HeadRows * data.HeadColumns * 3;
            float[] residual = ws != null ? HeadLattice.Scratch.Take(ref ws.Residual, size) : new float[size];
            if (ws != null) Array.Clear(residual, 0, size);
            for (int c = 0; c < coefficients.Length; c++)
            {
                double k = coefficients[c];
                int from = c * size;
                for (int at = 0; at < size; at++) residual[at] = (float)(residual[at] + k * data.HeadBasis[from + at]);
            }
            return residual;
        }
    }
}
