using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// A cloth trapper made on the horse that is drawn (<see cref="HorseBase.Fit"/>), in place of the bake's: that one was hung on the page's leaner loft, so the
    /// drawn barrel came through it in patches, and it was two flat panels cut square before the shoulder and behind the hip. This is one cloth from the
    /// chest round either side to behind the tail: it lies on the back and falls from the barrel's widest in shallow folds to a hem under the stifle, open before and
    /// behind for the legs. Behind the saddle and before it its two sides meet over his back. Its lower part goes some way with the leg under it, its two ends the whole way nearly, so a leg
    /// thrown out at a gallop takes the edge along and does not come through it. At rest else; no swing.
    /// </summary>
    public static class HorseTrapper
    {
        // (withers) How far it stands off the coat, its hem over the ground, how far it is let out at the hem, its folds' depth there
        private const double Off = 0.016, Hem = 0.36, Flare = 0.035, Fold = 0.011;
        // Columns from the chest to behind the tail, closer at both ends where the trunk rounds in; rows laid on the back and the ribs; rows hanging
        private const int Columns = 33, Laid = 7, Hung = 6;
        // (its first row's angle from straight out: under the saddle; the share of a leg's swing the hem over it takes)
        private const double Top = 1.32, WithLeg = 0.42, EndWithLeg = 0.85;
        // (where the saddle sits on his back, withers from the middle: the cloth is open there under it)
        private const double SaddleBack = -0.2, SaddleFront = 0.12, Closes = 0.06;

        public const string Tile = "trapper";

        // (how near a place a point of the horse counts, withers)
        private const double About = 0.05;

        /// <summary>How far out (withers) the drawn horse stands about a place on his side: the farthest of his points near it, less the farther from it they are.</summary>
        private static double Clear(double x, double y, double z)
        {
            HorseBaseMesh mesh = HorseBase.Mesh();
            float[] points = mesh.Points;
            byte[] weights = mesh.Weights;
            double most = 0;
            for (int v = 0; v < mesh.Count; v++)
            {
                double dx = points[v * 3] - x, dy = points[v * 3 + 1] - y, off = Math.Sqrt(dx * dx + dy * dy);
                // (not his neck, his head or his tail: bones 1 and 2)
                if (off > About || points[v * 3 + 2] < z - 0.08 || weights[v * 3] == 1 || weights[v * 3] == 2 || mesh.Tail[v] > 0) continue;
                most = Math.Max(most, points[v * 3 + 2] - 0.25 * off);
            }
            return most;
        }

        /// <summary>The cloth for a horse of <paramref name="withers"/> m: a soft piece of the body, painted white (its colour is the horse's own, HorseTackRenderer).</summary>
        public static TackPiece Of(double withers)
        {
            _shape ??= Shape(1);
            var positions = new float[_shape.Positions.Length];
            for (int k = 0; k < positions.Length; k++) positions[k] = (float)(_shape.Positions[k] * withers);
            return new TackPiece
            {
                Part = _shape.Part, Kind = _shape.Kind, Tile = Tile, Vertices = _shape.Vertices, Positions = positions, Normals = _shape.Normals, Colours = _shape.Colours, Indices = _shape.Indices,
                Bones = _shape.Bones, Weights = _shape.Weights,
            };
        }

        private static double Smooth(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

        /// <summary>
        /// The saddle and its straps over the cloth: what of <paramref name="piece"/> (his saddle, girth and straps, a soft piece of the body) lies above the barrel's widest stands just out of the
        /// cloth, what lies lower goes just under it. They were made for a bare horse, and came out of the cloth in dark patches.
        /// </summary>
        public static TackPiece Over(TackPiece piece, double withers)
        {
            _shape ??= Shape(1);
            var positions = (float[])piece.Positions.Clone();
            for (int v = 0; v < piece.Vertices; v++)
            {
                double z = positions[v * 3 + 2], y = positions[v * 3 + 1] / withers;
                double cloth = Lies(positions[v * 3] / withers, y);
                if (double.IsNaN(cloth) || Math.Abs(z) < 0.02 * withers) continue;
                // (as far out of the cloth as it stood out of his side, so the flap still lies on the saddle's own cloth: all at one height they cut through each other)
                double side = Math.Abs(z) / withers, stood = Math.Max(0, Math.Min(0.06, side - Clear(positions[v * 3] / withers, y, side)));
                double at = y > Widest ? Math.Max(side, cloth + 0.004 + stood) : Math.Min(side, cloth - 0.012);
                positions[v * 3 + 2] = (float)(Math.Sign(z) * at * withers);
            }
            return new TackPiece { Part = piece.Part, Kind = piece.Kind, Tile = piece.Tile, Vertices = piece.Vertices, Positions = positions, Normals = piece.Normals, Colours = piece.Colours, Uvs = piece.Uvs,
                Indices = piece.Indices, Hair = piece.Hair, BlueVertices = piece.BlueVertices, BlueColours = piece.BlueColours, Bones = piece.Bones, Weights = piece.Weights };
        }

        // (the barrel's widest, withers from the ground)
        private const double Widest = 0.66;

        /// <summary>How far out the cloth's outer face lies on his side at a place (withers); NaN where there is none.</summary>
        private static double Lies(double x, double y)
        {
            float[] p = _shape.Positions;
            int[] tri = _shape.Indices;
            double most = double.NaN;
            // (the first side's outer faces: the first quarter of the triangles)
            for (int t = 0; t < tri.Length / 4; t += 3)
            {
                int a = tri[t] * 3, b = tri[t + 1] * 3, c = tri[t + 2] * 3;
                double d = (p[b + 1] - p[c + 1]) * (p[a] - p[c]) + (p[c] - p[b]) * (p[a + 1] - p[c + 1]);
                if (Math.Abs(d) < 1e-12) continue;
                double u = ((p[b + 1] - p[c + 1]) * (x - p[c]) + (p[c] - p[b]) * (y - p[c + 1])) / d, w = ((p[c + 1] - p[a + 1]) * (x - p[c]) + (p[a] - p[c]) * (y - p[c + 1])) / d;
                if (u < -0.01 || w < -0.01 || u + w > 1.01) continue;
                double z = u * p[a + 2] + w * p[b + 2] + (1 - u - w) * p[c + 2];
                if (double.IsNaN(most) || z > most) most = z;
            }
            return most;
        }

        private static TackPiece _shape;

        private static TackPiece Shape(double withers)
        {
            HorseFit fit = HorseBase.Fit();
            double[] fore = HorseBaseData.Legs[0][0], hind = HorseBaseData.Legs[2][0];
            const int columns = Columns, rows = Laid + Hung;
            var positions = new List<float>();
            var bones = new List<int>();
            var weights = new List<float>();
            var at = new double[3];
            for (int s = 0; s < 2; s++)
            {
                int side = s == 0 ? 1 : -1;
                for (int c = 0; c < columns; c++)
                {
                    double x = fit.TrunkTo + (fit.TrunkFrom - fit.TrunkTo) * (0.5 - 0.5 * Math.Cos(Math.PI * c / (columns - 1)));
                    // (the neck stands out of the trunk's front: the cloth begins under it there)
                    double ahead = Math.Max(0, Math.Min(1, (x - fit.NeckPivot[0] + 0.12) / 0.14)), line = fit.NeckPivot[1] + 0.16 * (1 - ahead) - 0.07 * ahead;
                    double open = Smooth((x - SaddleBack + Closes) / Closes) * Smooth((SaddleFront + Closes - x) / Closes), top = Math.PI / 2 + (Top - Math.PI / 2) * open;
                    double first = top, out0 = 0, widest = 0;
                    for (double a = top; a > -0.5; a -= 0.03)
                    {
                        fit.BodyAt(x, a, Off, at);
                        if (ahead > 0 && at[1] > line) { first = a; continue; }
                        if (at[2] > widest) { widest = at[2]; out0 = a; }
                    }
                    first = Math.Max(first, out0 + 0.05);
                    double px = 0, py = 0, pz = 0, level = 0;
                    for (int r = 0; r < rows; r++)
                    {
                        double low = 0;
                        if (r < Laid)
                        {
                            fit.BodyAt(x, first + (out0 - first) * r / (Laid - 1), Off, at);
                            px = at[0]; py = level = at[1]; pz = at[2];
                        }
                        else
                        {
                            low = (r - Laid + 1) / (double)Hung;
                            double fold = Math.Cos(c * 2.4 + 0.6 * Math.Sin(c * 1.1)), stands = (Flare + Fold * fold) * low;
                            // (let out ahead at the chest and behind at the tail, to the sides between)
                            double end = Math.Pow(2.0 * c / (columns - 1) - 1, 3);
                            px = at[0] - end * stands;
                            py = level + (Hem - level) * low - 0.012 * low * Math.Abs(fold);
                            pz = at[2] + (1 - Math.Abs(end)) * stands;
                        }
                        // (never inside him: the shoulder and the stifle stand out past the trunk's own round)
                        // (and the two sides one over his back)
                        if (r == 0 && open <= 0 && ahead <= 0) pz = 0;
                        else pz = Math.Max(pz, Clear(px, py, pz) + Off * (r < Laid ? 0.8 : 1 + low));
                        positions.Add((float)(px * withers));
                        positions.Add((float)(py * withers));
                        positions.Add((float)(side * pz * withers));
                        double nearFore = Math.Exp(-Math.Pow((px - fore[0]) / 0.16, 2)), nearHind = Math.Exp(-Math.Pow((px - hind[0]) / 0.16, 2));
                        // (each side's upper leg: bones 3, 6, 9, 12, lFore rFore lHind rHind)
                        int leg = (nearFore >= nearHind ? 0 : 2) + (Math.Sign(fore[2]) == side ? 0 : 1);
                        double past = Smooth(Math.Max(px - fore[0], hind[0] - px) / 0.1);
                        float share = (float)((WithLeg + (EndWithLeg - WithLeg) * past) * Math.Pow(low, 1.5) * Math.Max(past, Math.Max(nearFore, nearHind)));
                        bones.Add(0); bones.Add(3 + leg * 3);
                        weights.Add(1 - share); weights.Add(share);
                    }
                }
            }
            var indices = new List<int>();
            for (int s = 0; s < 2; s++)
                for (int c = 0; c < columns - 1; c++)
                    for (int r = 0; r < rows - 1; r++)
                    {
                        int a = (s * columns + c) * rows + r, b = a + rows;
                        // (each side wound to face out)
                        if (s == 0) { indices.Add(a); indices.Add(b); indices.Add(a + 1); indices.Add(b); indices.Add(b + 1); indices.Add(a + 1); }
                        else { indices.Add(a); indices.Add(a + 1); indices.Add(b); indices.Add(b); indices.Add(a + 1); indices.Add(b + 1); }
                    }
            // (seen from within too: under a lifted hem, between the legs)
            int count = positions.Count / 3, faces = indices.Count;
            float[] normals = HorseModel.VertexNormals(positions.ToArray(), indices.ToArray(), count);
            for (int v = 0; v < count; v++)
            {
                for (int k = 0; k < 3; k++) positions.Add(positions[v * 3 + k] - 0.002f * normals[v * 3 + k]);
                bones.Add(bones[v * 2]); bones.Add(bones[v * 2 + 1]);
                weights.Add(weights[v * 2]); weights.Add(weights[v * 2 + 1]);
            }
            for (int t = 0; t < faces; t += 3) { indices.Add(count + indices[t]); indices.Add(count + indices[t + 2]); indices.Add(count + indices[t + 1]); }
            var both = new float[count * 6];
            var colours = new float[count * 6];
            for (int v = 0; v < count * 3; v++) { both[v] = normals[v]; both[count * 3 + v] = -normals[v]; colours[v] = 1f; colours[count * 3 + v] = 0.6f; }
            return new TackPiece
            {
                Part = TackFile.Body, Kind = TackFile.Soft, Tile = Tile, Vertices = count * 2, Positions = positions.ToArray(), Normals = both, Colours = colours, Indices = indices.ToArray(),
                Bones = bones.ToArray(), Weights = weights.ToArray(),
            };
        }
    }
}
