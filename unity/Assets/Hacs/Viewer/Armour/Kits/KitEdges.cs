using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// How far (m) each point of a coarse kit is from the edge of its piece, for the kit's shader to draw what the near level models there (a bound hem, a turned rim). Measured in the kit's own rest
    /// shape, a piece being triangles of one part and one stuff that meet; an edge is a side only one of them has. A triangle with every corner on an edge would be all edge, so it gets a
    /// point in its middle. No UnityEngine here.
    /// </summary>
    public sealed class KitEdges
    {
        /// <summary>The furthest told apart (m); a piece narrower than <see cref="Thin"/> to its middle has no inside to measure from and is all this far.</summary>
        public const float Most = 0.1f, Thin = 0.018f;

        /// <summary>The triangles, some in three; a point past the kit's own is the middle of three of them (<see cref="Middles"/>, in turn).</summary>
        public int[] Index;
        public float[] Distance;
        /// <summary>Three of the kit's points for each point added.</summary>
        public int[] Middles;

        public KitEdges(KitFile kit) : this(kit.Position, kit.Index, kit.Zone, kit.Part) { }

        public KitEdges(float[] position, int[] index, byte[] zone, byte[] part)
        {
            int points = position.Length / 3;
            // points of one part in one place are one corner
            var corner = new int[points];
            var known = new Dictionary<(int, int, int, int), int>();
            var at = new List<D3>();
            D3 Of(int v) => new D3(position[v * 3], position[v * 3 + 1], position[v * 3 + 2]);
            for (int v = 0; v < points; v++)
            {
                D3 p = Of(v);
                var key = ((int)Math.Round(p.X * 5000), (int)Math.Round(p.Y * 5000), (int)Math.Round(p.Z * 5000), (int)part[v]);
                if (!known.TryGetValue(key, out corner[v])) { known[key] = corner[v] = at.Count; at.Add(p); }
            }
            var piece = new int[at.Count];
            for (int c = 0; c < piece.Length; c++) piece[c] = c;
            int Piece(int c) { while (piece[c] != c) c = piece[c] = piece[piece[c]]; return c; }
            var sides = new Dictionary<(int, int, int), int>();
            for (int t = 0; t < index.Length; t += 3)
                for (int s = 0; s < 3; s++)
                {
                    int a = corner[index[t + s]], b = corner[index[t + (s + 1) % 3]];
                    piece[Piece(a)] = Piece(b);
                    var side = (Math.Min(a, b), Math.Max(a, b), (int)zone[index[t]]);
                    sides.TryGetValue(side, out int had);
                    sides[side] = had + 1;
                }
            var rims = new Dictionary<(int, int), List<(D3, D3)>>();
            foreach (KeyValuePair<(int, int, int), int> side in sides)
            {
                if (side.Value != 1) continue;
                var of = (Piece(side.Key.Item1), side.Key.Item3);
                if (!rims.TryGetValue(of, out List<(D3, D3)> rim)) rims[of] = rim = new List<(D3, D3)>();
                rim.Add((at[side.Key.Item1], at[side.Key.Item2]));
            }
            float Far(in D3 p, (int, int) of)
            {
                double best = Most * (double)Most;
                if (rims.TryGetValue(of, out List<(D3, D3)> rim))
                    foreach ((D3 a, D3 b) in rim)
                    {
                        D3 along = D3.Sub(b, a), from = D3.Sub(p, a);
                        double share = Math.Max(0, Math.Min(1, D3.Dot(from, along) / Math.Max(1e-12, D3.Dot(along, along))));
                        D3 off = D3.Sub(from, D3.Scale(along, share));
                        best = Math.Min(best, D3.Dot(off, off));
                    }
                return best < 1e-6 ? 0 : (float)Math.Sqrt(best);
            }
            var distance = new List<float>(points);
            var deepest = new Dictionary<(int, int), float>();
            for (int v = 0; v < points; v++)
            {
                var of = (Piece(corner[v]), (int)zone[v]);
                float d = Far(Of(v), of);
                distance.Add(d);
                deepest.TryGetValue(of, out float most);
                deepest[of] = Math.Max(most, d);
            }
            for (int v = 0; v < points; v++) if (deepest[(Piece(corner[v]), zone[v])] < Thin) distance[v] = Most;
            var triangles = new List<int>(index.Length);
            var middles = new List<int>();
            for (int t = 0; t < index.Length; t += 3)
            {
                int a = index[t], b = index[t + 1], c = index[t + 2];
                if (distance[a] > 0 || distance[b] > 0 || distance[c] > 0) { triangles.Add(a); triangles.Add(b); triangles.Add(c); continue; }
                int m = distance.Count;
                middles.Add(a); middles.Add(b); middles.Add(c);
                distance.Add(Far(D3.Scale(D3.Add(Of(a), D3.Add(Of(b), Of(c))), 1.0 / 3), (Piece(corner[a]), zone[a])));
                foreach ((int p, int q) in new[] { (a, b), (b, c), (c, a) }) { triangles.Add(p); triangles.Add(q); triangles.Add(m); }
            }
            Index = triangles.ToArray();
            Distance = distance.ToArray();
            Middles = middles.ToArray();
        }

        /// <summary>The kit's values (<paramref name="width"/> a point) with the added points', the mean of their three.</summary>
        public float[] Grown(float[] values, int width)
        {
            var grown = new float[Distance.Length * width];
            Array.Copy(values, grown, values.Length);
            int first = values.Length / width;
            for (int m = 0; m < Middles.Length; m += 3)
                for (int w = 0; w < width; w++) grown[(first + m / 3) * width + w] = (values[Middles[m] * width + w] + values[Middles[m + 1] * width + w] + values[Middles[m + 2] * width + w]) / 3;
            return grown;
        }

        /// <summary>The kit's marks (one a point) with the added points', their first corner's.</summary>
        public byte[] Grown(byte[] marks)
        {
            var grown = new byte[Distance.Length];
            Array.Copy(marks, grown, marks.Length);
            for (int m = 0; m < Middles.Length; m += 3) grown[marks.Length + m / 3] = marks[Middles[m]];
            return grown;
        }

        /// <summary>The bones and weights (four a point) with the added points', the four heaviest of their corners'.</summary>
        public void Grown(int[] bones, float[] weights, out int[] grownBones, out float[] grownWeights)
        {
            int first = bones.Length / 4;
            grownBones = new int[Distance.Length * 4];
            grownWeights = new float[Distance.Length * 4];
            Array.Copy(bones, grownBones, bones.Length);
            Array.Copy(weights, grownWeights, weights.Length);
            var shares = new float[256];
            for (int m = 0; m < Middles.Length; m += 3)
            {
                Array.Clear(shares, 0, shares.Length);
                for (int c = 0; c < 3; c++) for (int s = 0; s < 4; s++) shares[bones[Middles[m + c] * 4 + s]] += weights[Middles[m + c] * 4 + s];
                float total = 0;
                int to = (first + m / 3) * 4;
                for (int s = 0; s < 4; s++)
                {
                    int most = 0;
                    for (int b = 1; b < shares.Length; b++) if (shares[b] > shares[most]) most = b;
                    grownBones[to + s] = most;
                    grownWeights[to + s] = shares[most];
                    total += shares[most];
                    shares[most] = 0;
                }
                for (int s = 0; s < 4; s++) grownWeights[to + s] /= total;
            }
        }
    }
}
