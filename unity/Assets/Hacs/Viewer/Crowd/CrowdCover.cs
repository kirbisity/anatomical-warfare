using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Crowd
{
    /// <summary>
    /// A crowd body's layers kept one inside another: src/crowdview.js coverLayers (:481) with its grid (layerGrid :298), ray casts (castLayer :336,
    /// rayTriangle :363), follow pass (followUnder :416) and compacting (compactTemplate :566). Ported in the source's order of operations:
    /// doubles where the JS has numbers, a float store (rounded) where it writes a Float32Array, an insertion-ordered list where it iterates a Map,
    /// a stable sort where it sorts. The template is changed in place; `Layers` returns `kept`, the old vertex of each new one.
    /// </summary>
    public static class CrowdCover
    {
        /// <summary>A hit of a ray on a layer (castLayer's `{ triangle, piece, u, v, t, along, skin }`).</summary>
        private struct Hit
        {
            public int Triangle, Piece;
            public double U, V, T, Along;
            public bool Skin;
        }

        /// <summary>A template's pieces and triangles sorted into cells for casting rays from its points (layerGrid).</summary>
        private sealed class Grid
        {
            public Dictionary<long, List<int>> Cells = new Dictionary<long, List<int>>();
            public double Cell;
            public int[] Piece;
            public int[] Indices;
            public float[] Position;
            public byte[] Variant;
            public short[] Segment;
            public int[] Tried;
            public int Rays;
            public bool Skin(int vertex) => Segment[vertex] >= 0;
        }

        private static int LayerCell(double cell, double value) => (int)(Math.Floor(value / cell) + 512);
        private static long LayerCellKey(long x, long y, long z) => (x * 1024 + y) * 1024 + z;

        /// <summary>Each vertex's piece: the connected run of triangles it is in (union-find over the indices).</summary>
        private static int[] PiecesOf(int count, int[] indices)
        {
            var parent = new int[count];
            for (int vertex = 0; vertex < count; vertex++) parent[vertex] = vertex;
            int Root(int vertex)
            {
                while (parent[vertex] != vertex)
                {
                    parent[vertex] = parent[parent[vertex]];
                    vertex = parent[vertex];
                }
                return vertex;
            }
            for (int corner = 0; corner + 2 < indices.Length; corner += 3)
            {
                int a = Root(indices[corner]);
                for (int k = 1; k <= 2; k++)
                {
                    int b = Root(indices[corner + k]);
                    if (a != b) parent[b] = a;
                }
            }
            for (int vertex = 0; vertex < count; vertex++) parent[vertex] = Root(vertex);
            return parent;
        }

        private static Grid LayerGrid(CrowdTemplate template, int[] indices, double cell)
        {
            float[] position = template.Position;
            var grid = new Grid
            {
                Cell = cell, Piece = PiecesOf(template.Vertices, indices), Indices = indices, Position = position,
                Variant = template.Variant ?? new byte[template.Vertices], Segment = template.VertexSegment, Tried = new int[indices.Length / 3],
            };
            Span<int> low = stackalloc int[3];
            Span<int> high = stackalloc int[3];
            for (int corner = 0; corner + 2 < indices.Length; corner += 3)
            {
                int a = indices[corner] * 3, b = indices[corner + 1] * 3, c = indices[corner + 2] * 3;
                for (int axis = 0; axis < 3; axis++)
                {
                    low[axis] = LayerCell(cell, Math.Min(position[a + axis], Math.Min(position[b + axis], position[c + axis])));
                    high[axis] = LayerCell(cell, Math.Max(position[a + axis], Math.Max(position[b + axis], position[c + axis])));
                }
                for (int x = low[0]; x <= high[0]; x++)
                    for (int y = low[1]; y <= high[1]; y++)
                        for (int z = low[2]; z <= high[2]; z++)
                        {
                            long key = LayerCellKey(x, y, z);
                            if (!grid.Cells.TryGetValue(key, out List<int> list)) grid.Cells.Add(key, list = new List<int>());
                            list.Add(corner);
                        }
            }
            return grid;
        }

        /// <summary>
        /// The first thing of another piece than `vertex`'s, drawn whenever it is, that a ray from the vertex along (dx, dy, dz) meets within `reach`,
        /// if it is a layer met as `side` asks (castLayer :336). Null (false) for none.
        /// </summary>
        private static bool CastLayer(Grid grid, int vertex, double dx, double dy, double dz, double reach, int side, double facing, bool skinLayer, out Hit best)
        {
            float[] position = grid.Position;
            int[] indices = grid.Indices;
            double ox = position[vertex * 3], oy = position[vertex * 3 + 1], oz = position[vertex * 3 + 2];
            int ray = ++grid.Rays;
            bool found = false;
            best = default;
            for (double along = 0; along <= reach + grid.Cell && !found; along += grid.Cell / 2)
            {
                long key = LayerCellKey(LayerCell(grid.Cell, ox + dx * along), LayerCell(grid.Cell, oy + dy * along), LayerCell(grid.Cell, oz + dz * along));
                if (!grid.Cells.TryGetValue(key, out List<int> list)) continue;
                for (int at = 0; at < list.Count; at++)
                {
                    int corner = list[at];
                    if (grid.Tried[corner / 3] == ray) continue;
                    grid.Tried[corner / 3] = ray;
                    int a = indices[corner];
                    if (grid.Piece[a] == grid.Piece[vertex]) continue;
                    if (grid.Variant[a] != CrowdConstants.VariantAlways && grid.Variant[a] != grid.Variant[vertex]) continue;
                    int b = indices[corner + 1], c = indices[corner + 2];
                    if (RayTriangle(position, ox, oy, oz, dx, dy, dz, a, b, c, out double t, out double u, out double v, out double alongTri) && t <= reach && (!found || t < best.T))
                    {
                        found = true;
                        best = new Hit { Triangle = corner, Piece = grid.Piece[a], U = u, V = v, T = t, Along = alongTri, Skin = grid.Skin(a) && grid.Skin(b) && grid.Skin(c) };
                    }
                }
            }
            return found && (skinLayer || !best.Skin) && side * best.Along >= facing;
        }

        /// <summary>Where a ray meets triangle a, b, c (rayTriangle :363): t, u, v and `along` (the cosine of its normal with the ray).</summary>
        private static bool RayTriangle(float[] position, double ox, double oy, double oz, double dx, double dy, double dz, int a, int b, int c, out double t, out double u, out double v, out double along)
        {
            t = u = v = along = 0;
            double e1x = (double)position[b * 3] - position[a * 3], e1y = (double)position[b * 3 + 1] - position[a * 3 + 1], e1z = (double)position[b * 3 + 2] - position[a * 3 + 2];
            double e2x = (double)position[c * 3] - position[a * 3], e2y = (double)position[c * 3 + 1] - position[a * 3 + 1], e2z = (double)position[c * 3 + 2] - position[a * 3 + 2];
            double nx = e1y * e2z - e1z * e2y, ny = e1z * e2x - e1x * e2z, nz = e1x * e2y - e1y * e2x;
            double area = JsMath.Hypot(nx, ny, nz);
            if (area < 1e-12) return false;
            double px = dy * e2z - dz * e2y, py = dz * e2x - dx * e2z, pz = dx * e2y - dy * e2x;
            double det = e1x * px + e1y * py + e1z * pz;
            if (Math.Abs(det) < 1e-12) return false;
            double inverse = 1 / det;
            double tx = ox - position[a * 3], ty = oy - position[a * 3 + 1], tz = oz - position[a * 3 + 2];
            u = (tx * px + ty * py + tz * pz) * inverse;
            if (u < 0 || u > 1) return false;
            double qx = ty * e1z - tz * e1y, qy = tz * e1x - tx * e1z, qz = tx * e1y - ty * e1x;
            v = (dx * qx + dy * qy + dz * qz) * inverse;
            if (v < 0 || u + v > 1) return false;
            t = (e2x * qx + e2y * qy + e2z * qz) * inverse;
            // (Not the vertex's own place: a cloth baked twice, its two sides one on the other.)
            if (!(t > 0.002)) return false;
            along = (nx * dx + ny * dy + nz * dz) / area;
            return true;
        }

        /// <summary>A vertex's weights as bone -> weight, in the order a JS Map would hold them (the bones as first met).</summary>
        private sealed class Weights
        {
            public readonly int[] Bone = new int[16];
            public readonly double[] Weight = new double[16];
            public int Count;
            public void Clear() => Count = 0;
            public int IndexOf(int bone)
            {
                for (int i = 0; i < Count; i++) if (Bone[i] == bone) return i;
                return -1;
            }
            public void Add(int bone, double weight)
            {
                int at = IndexOf(bone);
                if (at >= 0) { Weight[at] = Weight[at] + weight; return; }
                Bone[Count] = bone;
                Weight[Count] = 0 + weight;
                Count++;
            }
            public double Get(int bone)
            {
                int at = IndexOf(bone);
                return at >= 0 ? Weight[at] : 0;
            }
        }

        /// <summary>weightsOf :385: the bones of a vertex whose weight is above zero, a bone met twice added.</summary>
        private static void WeightsOf(ushort[] skinIndex, float[] skinWeight, int vertex, Weights into)
        {
            into.Clear();
            for (int slot = 0; slot < 4; slot++)
            {
                double weight = skinWeight[vertex * 4 + slot];
                if (weight > 0) into.Add(skinIndex[vertex * 4 + slot], weight);
            }
        }

        private sealed class Scratch
        {
            public readonly Weights Own = new Weights(), Over = new Weights(), Corner = new Weights();
        }

        /// <summary>How differently a vertex and the point of its cover are moved by the bones (weightGap :395): the sum of their weights' differences.</summary>
        private static double WeightGap(Grid grid, ushort[] skinIndex, float[] skinWeight, int vertex, in Hit cover, Scratch s)
        {
            WeightsOf(skinIndex, skinWeight, vertex, s.Own);
            s.Over.Clear();
            for (int at = 0; at < 3; at++)
            {
                int corner = grid.Indices[cover.Triangle + at];
                double share = at == 0 ? 1 - cover.U - cover.V : at == 1 ? cover.U : cover.V;
                WeightsOf(skinIndex, skinWeight, corner, s.Corner);
                for (int i = 0; i < s.Corner.Count; i++)
                {
                    int bone = s.Corner.Bone[i];
                    int found = s.Over.IndexOf(bone);
                    double was = found >= 0 ? s.Over.Weight[found] : 0;
                    double value = was + s.Corner.Weight[i] * share;
                    if (found >= 0) s.Over.Weight[found] = value; else { s.Over.Bone[s.Over.Count] = bone; s.Over.Weight[s.Over.Count] = value; s.Over.Count++; }
                }
            }
            double gap = 0;
            // (The own bones, then the cover's that are not the vertex's: the order of `new Set([...own.keys(), ...over.keys()])`.)
            for (int i = 0; i < s.Own.Count; i++) gap += Math.Abs(s.Own.Weight[i] - s.Over.Get(s.Own.Bone[i]));
            for (int i = 0; i < s.Over.Count; i++)
            {
                if (s.Own.IndexOf(s.Over.Bone[i]) >= 0) continue;
                gap += Math.Abs(0 - s.Over.Weight[i]);
            }
            return gap;
        }

        private sealed class Cover
        {
            public Dictionary<long, int> CoveredBy = new Dictionary<long, int>();
            public int OverMin;
            private static long Key(int piece, int layer) => ((long)piece << 32) | (uint)layer;
            public void Count(int piece, int layer)
            {
                long key = Key(piece, layer);
                CoveredBy.TryGetValue(key, out int count);
                CoveredBy[key] = count + 1;
            }
            public bool Over(int piece, int layer)
            {
                CoveredBy.TryGetValue(Key(piece, layer), out int under);
                CoveredBy.TryGetValue(Key(layer, piece), out int other);
                return under >= OverMin && under > 2 * other;
            }
        }

        /// <summary>
        /// Each point of a piece lying over another takes the weights of the point under it, where the two are weighted apart by more than `together`
        /// (followUnder :416): three passes, so a coat over a shirt over the skin takes the skin's through the shirt.
        /// </summary>
        private static void FollowUnder(Grid grid, CrowdTemplate template, bool[] used, int steelFrom, double reach, double facing, double together, Cover cover, Scratch s)
        {
            ushort[] skinIndex = template.SkinIndex;
            float[] skinWeight = template.SkinWeight;
            float[] normal = template.Normal;
            int count = template.Vertices;
            var steel = new byte[count];
            for (int corner = steelFrom; corner < grid.Indices.Length; corner++) steel[grid.Indices[corner]] = 1;
            // (A Map in insertion order: ascending vertex.)
            var unders = new List<int>();
            var underHit = new Dictionary<int, Hit>();
            for (int vertex = 0; vertex < count; vertex++)
            {
                if (!used[vertex] || grid.Skin(vertex) || (steel[vertex] != 0 && skinWeight[vertex * 4] >= 0.999)) continue;
                double nx = normal[vertex * 3], ny = normal[vertex * 3 + 1], nz = normal[vertex * 3 + 2];
                if (CastLayer(grid, vertex, -nx, -ny, -nz, reach, -1, facing, true, out Hit under) && cover.Over(under.Piece, grid.Piece[vertex]))
                {
                    unders.Add(vertex);
                    underHit[vertex] = under;
                }
            }
            float[] position = template.Position;
            bool Alongside(int vertex, int bone)
            {
                if (!template.FrameHasEnd[bone]) return true;
                double a0 = template.FrameEnd[bone * 3] - template.FrameOrigin[bone * 3];
                double a1 = template.FrameEnd[bone * 3 + 1] - template.FrameOrigin[bone * 3 + 1];
                double a2 = template.FrameEnd[bone * 3 + 2] - template.FrameOrigin[bone * 3 + 2];
                double length = a0 * a0 + a1 * a1 + a2 * a2;
                double sum = 0;
                sum = sum + (position[vertex * 3] - template.FrameOrigin[bone * 3]) * a0;
                sum = sum + (position[vertex * 3 + 1] - template.FrameOrigin[bone * 3 + 1]) * a1;
                sum = sum + (position[vertex * 3 + 2] - template.FrameOrigin[bone * 3 + 2]) * a2;
                double t = sum / (length != 0 && !double.IsNaN(length) ? length : 1);
                return t >= 0 && t <= 1;
            }
            var next = new List<int>();
            var nextBones = new List<int[]>();
            var nextWeights = new List<double[]>();
            var tally = new Weights();
            for (int pass = 0; pass < 3; pass++)
            {
                next.Clear();
                nextBones.Clear();
                nextWeights.Clear();
                foreach (int vertex in unders)
                {
                    Hit under = underHit[vertex];
                    if (WeightGap(grid, skinIndex, skinWeight, vertex, under, s) <= together) continue;
                    tally.Clear();
                    for (int at = 0; at < 3; at++)
                    {
                        double share = at == 0 ? 1 - under.U - under.V : at == 1 ? under.U : under.V;
                        WeightsOf(skinIndex, skinWeight, grid.Indices[under.Triangle + at], s.Corner);
                        for (int i = 0; i < s.Corner.Count; i++)
                        {
                            int found = tally.IndexOf(s.Corner.Bone[i]);
                            double was = found >= 0 ? tally.Weight[found] : 0;
                            double value = was + s.Corner.Weight[i] * share;
                            if (found >= 0) tally.Weight[found] = value; else { tally.Bone[tally.Count] = s.Corner.Bone[i]; tally.Weight[tally.Count] = value; tally.Count++; }
                        }
                    }
                    // (A stable sort, heaviest first, the first four.)
                    int n = tally.Count;
                    var order = new int[n];
                    for (int i = 0; i < n; i++) order[i] = i;
                    for (int i = 1; i < n; i++)
                    {
                        int held = order[i];
                        int j = i - 1;
                        while (j >= 0 && tally.Weight[order[j]] < tally.Weight[held])
                        {
                            order[j + 1] = order[j];
                            j--;
                        }
                        order[j + 1] = held;
                    }
                    if (n == 0) throw new InvalidOperationException("crowd cover: a point took no weights from the one under it");
                    int keep = Math.Min(4, n);
                    if (!Alongside(vertex, tally.Bone[order[0]])) continue;
                    var bones = new int[keep];
                    var weights = new double[keep];
                    for (int i = 0; i < keep; i++)
                    {
                        bones[i] = tally.Bone[order[i]];
                        weights[i] = tally.Weight[order[i]];
                    }
                    next.Add(vertex);
                    nextBones.Add(bones);
                    nextWeights.Add(weights);
                }
                if (next.Count == 0) break;
                for (int k = 0; k < next.Count; k++)
                {
                    int vertex = next[k];
                    double[] weights = nextWeights[k];
                    double sum = 0;
                    for (int i = 0; i < weights.Length; i++) sum = sum + weights[i];
                    if (sum == 0 || double.IsNaN(sum)) sum = 1;
                    for (int slot = 0; slot < 4; slot++)
                    {
                        skinIndex[vertex * 4 + slot] = (ushort)(slot < weights.Length ? nextBones[k][slot] : 0);
                        skinWeight[vertex * 4 + slot] = (float)((slot < weights.Length ? weights[slot] : 0) / sum);
                    }
                }
            }
        }

        /// <summary>
        /// A crowd body's layers kept one inside another (crowdview.js coverLayers :481). In place; returns `kept` (the old vertex of each new one),
        /// for another colouring of the same shape to be cut to (<see cref="CrowdShape.KeptOf(float[], int[], int)"/>).
        /// </summary>
        public static int[] Layers(CrowdTemplate template, CrowdConfig config = null)
        {
            config ??= CrowdConfig.Page;
            double reach = config.CoverReach, facing = config.CoverFacing, cell = config.CoverCell, pull = config.CoverPull, gap = config.CoverGap, together = config.CoverTogether;
            int steelFrom = template.BodyIndex.Length;
            var drawn = new int[template.BodyIndex.Length + template.SteelIndex.Length];
            Array.Copy(template.BodyIndex, 0, drawn, 0, template.BodyIndex.Length);
            Array.Copy(template.SteelIndex, 0, drawn, template.BodyIndex.Length, template.SteelIndex.Length);
            Grid grid = LayerGrid(template, drawn, cell);
            float[] position = template.Position;
            float[] normal = template.Normal;
            int count = template.Vertices;
            var used = new bool[count];
            for (int corner = 0; corner + 2 < drawn.Length; corner += 3)
                for (int k = 0; k < 3; k++) used[drawn[corner + k]] = true;
            var covers = new Hit[count];
            var covered0 = new bool[count];
            for (int vertex = 0; vertex < count; vertex++)
                if (used[vertex]) covered0[vertex] = CastLayer(grid, vertex, normal[vertex * 3], normal[vertex * 3 + 1], normal[vertex * 3 + 2], reach, 1, facing, false, out covers[vertex]);
            ushort[] skinIndex = template.SkinIndex;
            float[] skinWeight = template.SkinWeight;
            var tally = new Cover { OverMin = config.CoverOverMin };
            for (int vertex = 0; vertex < count; vertex++)
                if (covered0[vertex]) tally.Count(grid.Piece[vertex], covers[vertex].Piece);
            var scratch = new Scratch();
            if (config.CoverFollow) FollowUnder(grid, template, used, steelFrom, config.CoverFollowReach, facing, together, tally, scratch);
            var underSome = new HashSet<int>();
            foreach (long key in tally.CoveredBy.Keys)
            {
                int piece = (int)(key >> 32), layer = (int)(uint)key;
                if (tally.Over(piece, layer)) underSome.Add(piece);
            }
            int pulled = 0;
            for (int vertex = 0; vertex < count; vertex++)
            {
                if (!used[vertex] || covered0[vertex] || !underSome.Contains(grid.Piece[vertex])) continue;
                double nx = normal[vertex * 3], ny = normal[vertex * 3 + 1], nz = normal[vertex * 3 + 2];
                if (!CastLayer(grid, vertex, -nx, -ny, -nz, pull, -1, facing, false, out Hit hit) || !tally.Over(grid.Piece[vertex], hit.Piece)) continue;
                position[vertex * 3] = (float)(position[vertex * 3] - nx * (hit.T + gap));
                position[vertex * 3 + 1] = (float)(position[vertex * 3 + 1] - ny * (hit.T + gap));
                position[vertex * 3 + 2] = (float)(position[vertex * 3 + 2] - nz * (hit.T + gap));
                covers[vertex] = hit;
                covered0[vertex] = true;
                pulled++;
            }
            var covered = new bool[count];
            int coveredCount = 0;
            for (int vertex = 0; vertex < count; vertex++)
            {
                covered[vertex] = covered0[vertex] && WeightGap(grid, skinIndex, skinWeight, vertex, covers[vertex], scratch) <= together;
                if (covered[vertex]) coveredCount++;
            }
            // (Not the ring of covered points next to what is not: at the edge of a layer the layer beneath must be there to be seen.)
            var edge = new bool[count];
            for (int corner = 0; corner + 2 < drawn.Length; corner += 3)
            {
                int a = drawn[corner], b = drawn[corner + 1], c = drawn[corner + 2];
                if (!(covered[a] && covered[b] && covered[c])) edge[a] = edge[b] = edge[c] = true;
            }
            var hidden = new bool[count];
            int hiddenCount = 0;
            for (int vertex = 0; vertex < count; vertex++)
            {
                hidden[vertex] = covered[vertex] && !edge[vertex];
                if (hidden[vertex]) hiddenCount++;
            }
            for (int which = 0; which < 4; which++)
            {
                int[] indices = template.IndexArray(which);
                var kept = new List<int>(indices.Length);
                for (int corner = 0; corner + 2 < indices.Length; corner += 3)
                {
                    if (hidden[indices[corner]] && hidden[indices[corner + 1]] && hidden[indices[corner + 2]]) continue;
                    kept.Add(indices[corner]);
                    kept.Add(indices[corner + 1]);
                    kept.Add(indices[corner + 2]);
                }
                template.SetIndexArray(which, kept.ToArray());
            }
            template.CoverStats = new CoverStats { Covered = coveredCount, Hidden = hiddenCount, Pulled = pulled };
            return Compact(template);
        }

        /// <summary>A template without the vertices no triangle uses (its attributes, colours, marks and indices renumbered); returns `kept` (compactTemplate :566).</summary>
        private static int[] Compact(CrowdTemplate template)
        {
            var used = new int[template.Vertices];
            for (int i = 0; i < used.Length; i++) used[i] = -1;
            for (int which = 0; which < 4; which++) foreach (int vertex in template.IndexArray(which)) used[vertex] = 0;
            var kept = new List<int>();
            for (int vertex = 0; vertex < used.Length; vertex++)
            {
                if (used[vertex] != 0) continue;
                used[vertex] = kept.Count;
                kept.Add(vertex);
            }
            int[] keptIds = kept.ToArray();
            template.Position = CrowdShape.KeptOf(template.Position, keptIds, 3);
            template.Normal = CrowdShape.KeptOf(template.Normal, keptIds, 3);
            template.SkinIndex = CrowdShape.KeptOf(template.SkinIndex, keptIds, 4);
            template.SkinWeight = CrowdShape.KeptOf(template.SkinWeight, keptIds, 4);
            template.Colors = CrowdShape.KeptOf(template.Colors, keptIds, 3);
            template.VertexSegment = CrowdShape.KeptOf(template.VertexSegment, keptIds, 1);
            template.Variant = CrowdShape.KeptOf(template.Variant, keptIds, 1);
            template.BakedOn = CrowdShape.KeptOf(template.BakedOn, keptIds, 1);
            for (int which = 0; which < 4; which++)
            {
                int[] indices = template.IndexArray(which);
                var renumbered = new int[indices.Length];
                for (int at = 0; at < indices.Length; at++) renumbered[at] = used[indices[at]];
                template.SetIndexArray(which, renumbered);
            }
            template.Vertices = keptIds.Length;
            return keptIds;
        }
    }
}
