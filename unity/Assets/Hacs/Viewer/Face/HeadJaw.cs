using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>The head's jaw line at an azimuth (basebody.js headJawLine's result): its height and distance from the upright axis, how far out the neck is to meet it, how the head's wall leans there, and the share of it that is wall.</summary>
    public struct JawPoint
    {
        public double Y, R, Fill, Slope, Wall;
        /// <summary>
        /// The under-jaw: how far the neck's top lies inside the line under the jaw's body (head radii), where the scan's neck ring stands so steeply under
        /// the line that the wall share would set the neck flush with it (Fill = R), and the chin's underside ran straight into the neck. The skirt's end and
        /// the base body's neck top (BaseBody.NeckUnderHead) are drawn in by it; the line itself, and the head above it, do not move.
        /// </summary>
        public double Inset;
    }

    /// <summary>
    /// basebody.js headJawLine and neckMarginAt (BASE_BODY.neckUnder): the jaw line of the head model (headlattice.js' lid ring) and the scan's
    /// neck under it (src/headrings-data.js), each smoothed round the head by a cosine series to the 4th. Used by the head lattice (its skirt) and by
    /// the base body's neck (BaseBody.NeckUnderHead). The JS keeps each line by its key (the sex and the morph's weights to two places), so a second
    /// head with the same key is given the first's: kept here too.
    /// </summary>
    public sealed class HeadJaw
    {
        // BASE_BODY.neckUnder
        public const double Throat = 0.914, From = 0.8, Rise = 0.12, Margin = 0.03, Clear = 0.08, Band = 0.4, Inward = 1, Shade = 0.3, Tuck = 0.6, WallMargin = 0.02;
        public const double ReachFrom = 1.4, ReachTo = 2;
        /// <summary>The under-jaw's least depth (head radii, about 12 mm), held from the chin round to UnderFrom and let go by UnderTo (radians from the front: 50 and 85 degrees), where the jaw's angle turns up to the ear and the neck's side rises under it.</summary>
        public const double UnderJaw = 0.12, UnderFrom = 0.87, UnderTo = 1.48;
        /// <summary>basebody.js HEAD_SKULL.</summary>
        public static readonly double[] Skull = { 0.94, 1.06, 0.86 };

        private readonly Func<double, double> _y, _r, _fill, _fillY, _aboveY, _aboveR;
        private static readonly Dictionary<string, HeadJaw> Lines = new Dictionary<string, HeadJaw>();
        /// <summary>Guards <see cref="Lines"/>: the armour's build runs on worker threads while the main thread lofts the bodies, and both ask for a line (slice T1).</summary>
        private static readonly object LinesLock = new object();

        private HeadJaw(Func<double, double>[] f) { _y = f[0]; _r = f[1]; _fill = f[2]; _fillY = f[3]; _aboveY = f[4]; _aboveR = f[5]; }

        /// <summary>neckMarginAt: how far inside the head's wall the neck's top is kept at a place of the line.</summary>
        public static double MarginAt(in JawPoint line) => Margin + (WallMargin - Margin) * line.Wall;

        /// <summary>headJawLine(female, morph): <paramref name="morph"/> null for none.</summary>
        public static HeadJaw Of(FaceData data, bool female, MorphWeights? morph)
        {
            string key = (female ? "true" : "false") + "|" + (morph.HasValue ? string.Join(",", Fixed2(morph.Value.Gaunt), Fixed2(morph.Value.Full), Fixed2(morph.Value.Defined), Fixed2(morph.Value.Square), Fixed2(morph.Value.Sag)) : "");
            HeadJaw had;
            lock (LinesLock) { if (Lines.TryGetValue(key, out had)) return had; }
            double[][] rings = data.Rings[female ? 1 : 0];
            // [which ring, what]: 1 is the point's own height, 0 its distance from the axis
            var spec = new[] { (0, false), (0, true), (1, true), (1, false), (2, false), (2, true) };
            var funcs = new Func<double, double>[6];
            for (int k = 0; k < 6; k++)
            {
                double[] flat = rings[spec[k].Item1];
                var pairs = new List<double[]>();
                for (int i = 0; i + 2 < flat.Length; i += 3)
                {
                    double px = flat[i], py = flat[i + 1], pz = flat[i + 2];
                    if (morph.HasValue)
                    {
                        FaceMorph.HeadPoint(px, py, pz, morph.Value, out double mx, out double my, out double mz);
                        px += (mx - px) * PhotoHead.MorphGain;
                        py += (my - py) * PhotoHead.MorphGain;
                        pz += (mz - pz) * PhotoHead.MorphGain;
                    }
                    px *= Skull[0]; py *= Skull[1]; pz *= Skull[2];
                    if (!(JsMath.Hypot(px, pz) > 1e-6)) continue;
                    pairs.Add(new[] { JsMath.Atan2(Math.Abs(pz), px), spec[k].Item2 ? JsMath.Hypot(px, pz) : py });
                }
                funcs[k] = CosineSeries(pairs, 4);
            }
            var line = new HeadJaw(funcs);
            // (made outside the lock: two threads may both make one, the same to the last bit, and the first kept is the one every caller gets)
            lock (LinesLock)
            {
                if (Lines.TryGetValue(key, out had)) return had;
                Lines[key] = line;
            }
            return line;
        }

        /// <summary>The cache of lines, for a test that starts from none.</summary>
        public static void Forget() { lock (LinesLock) Lines.Clear(); }

        private static string Fixed2(double v) => v.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The line at an azimuth (0 in front, to pi behind).</summary>
        public JawPoint At(double angle)
        {
            double hy = _y(angle), hr = _r(angle), ly = _fillY(angle), lr = _fill(angle);
            double steep = Math.Abs(hy - ly) / Math.Max(1e-6, Math.Abs(hr - lr));
            double wall = Math.Min(1, Math.Max(0, (steep - 0.5) / 1));
            double share = wall * wall * (3 - 2 * wall);
            double lean = (hr - _aboveR(angle)) / Math.Min(-1e-6, hy - _aboveY(angle));
            double fill = Math.Min(hr, lr + (hr - lr) * share);
            double round = Math.Min(1, Math.Max(0, (Math.Abs(angle) - UnderFrom) / (UnderTo - UnderFrom)));
            double under = UnderJaw * (1 - round * round * (3 - 2 * round));
            return new JawPoint { Y = hy, R = hr, Fill = fill, Slope = Math.Max(-1, Math.Min(1, lean)) * share, Wall = share, Inset = Math.Max(0, fill - (hr - under)) };
        }

        /// <summary>A least-squares cosine series round the head through [angle, value] pairs.</summary>
        private static Func<double, double> CosineSeries(List<double[]> points, int harmonics)
        {
            int size = harmonics + 1;
            var normal = new double[size, size];
            for (int i = 0; i < size; i++) normal[i, i] = 1e-6;
            var right = new double[size];
            var basis = new double[size];
            foreach (double[] pair in points)
            {
                for (int k = 0; k < size; k++) basis[k] = JsMath.Cos(k * pair[0]);
                for (int i = 0; i < size; i++)
                {
                    right[i] += basis[i] * pair[1];
                    for (int j = 0; j < size; j++) normal[i, j] += basis[i] * basis[j];
                }
            }
            for (int i = 0; i < size; i++)
            {
                for (int k = i + 1; k < size; k++)
                {
                    double f = normal[k, i] / normal[i, i];
                    for (int j = i; j < size; j++) normal[k, j] -= f * normal[i, j];
                    right[k] -= f * right[i];
                }
            }
            var c = new double[size];
            for (int i = size - 1; i >= 0; i--)
            {
                double sum = right[i];
                for (int j = i + 1; j < size; j++) sum -= normal[i, j] * c[j];
                c[i] = sum / normal[i, i];
            }
            return angle =>
            {
                double total = 0;
                for (int k = 0; k < size; k++) total += c[k] * JsMath.Cos(k * Math.Abs(angle));
                return total;
            };
        }
    }
}
