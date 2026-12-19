using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// (round 17) How far inside a narrow opening of the garment each cloth point lies: the neck hole, the arm holes, a sleeve's end. The garment's
    /// edges are the lofted armour's open edges (an edge only one triangle has, the points welded by place); a run of them whose span is small is a
    /// narrow opening, and a cloth point's share is 1 on such an edge, falling to 0 a hand's breadth (<see cref="Reach"/>) from it. A cape's or a
    /// coat's hem runs round the whole man and is no narrow opening, so nothing of it is marked. The showcase shader darkens a cloth's back face by the
    /// share (HacsUrpForward: the inside of a hole, which the light hardly reaches, was lit as its outside).
    /// </summary>
    public static class ClothOpenings
    {
        /// <summary>The widest span (m, a run's box diagonal) a narrow opening has: a neck hole is about 0.2, an arm hole 0.2, a coat's hem over 0.5.</summary>
        public const float Narrow = 0.32f;
        /// <summary>How far in from its edge (m) an opening's inside is shaded.</summary>
        public const float Reach = 0.09f;
        private const float Weld = 0.001f;

        /// <summary>
        /// The share for every point (zeros but on <paramref name="cloth"/>'s points). <paramref name="positions"/>: three a point;
        /// <paramref name="all"/>: every triangle of the mesh (three corners each), for its open edges; <paramref name="cloth"/>: the cloth part's.
        /// </summary>
        public static float[] Of(float[] positions, int count, IList<int[]> all, int[] cloth)
        {
            var share = new float[count];
            if (cloth == null || cloth.Length == 0) return share;
            // the points welded by place (a seam in the coordinates splits a point, which is no open edge)
            var ids = new int[count];
            var byPlace = new Dictionary<(int, int, int), int>(count);
            var firstOf = new List<int>();
            for (int v = 0; v < count; v++)
            {
                var key = ((int)Math.Round(positions[v * 3] / Weld), (int)Math.Round(positions[v * 3 + 1] / Weld), (int)Math.Round(positions[v * 3 + 2] / Weld));
                if (!byPlace.TryGetValue(key, out int id)) { id = firstOf.Count; byPlace[key] = id; firstOf.Add(v); }
                ids[v] = id;
            }
            var edges = new Dictionary<long, int>();
            void Count(int a, int b)
            {
                if (a == b) return;
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                edges[key] = edges.TryGetValue(key, out int n) ? n + 1 : 1;
            }
            foreach (int[] indices in all)
                for (int t = 0; t + 2 < indices.Length; t += 3)
                {
                    int a = ids[indices[t]], b = ids[indices[t + 1]], c = ids[indices[t + 2]];
                    if (a == b || b == c || c == a) continue;
                    Count(a, b); Count(b, c); Count(c, a);
                }
            // the open edges' runs (joined where they share a point), each run's box
            int welded = firstOf.Count;
            var parent = new int[welded];
            for (int i = 0; i < welded; i++) parent[i] = i;
            int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
            var open = new bool[welded];
            foreach (KeyValuePair<long, int> e in edges)
            {
                if (e.Value != 1) continue;
                int a = (int)(e.Key >> 32), b = (int)(e.Key & 0xffffffff);
                open[a] = open[b] = true;
                int ra = Find(a), rb = Find(b);
                if (ra != rb) parent[ra] = rb;
            }
            var boxes = new Dictionary<int, float[]>();
            for (int i = 0; i < welded; i++)
            {
                if (!open[i]) continue;
                int r = Find(i), v = firstOf[i];
                if (!boxes.TryGetValue(r, out float[] box)) boxes[r] = box = new[] { float.MaxValue, float.MaxValue, float.MaxValue, float.MinValue, float.MinValue, float.MinValue, 0f };
                for (int axis = 0; axis < 3; axis++)
                {
                    box[axis] = Math.Min(box[axis], positions[v * 3 + axis]);
                    box[3 + axis] = Math.Max(box[3 + axis], positions[v * 3 + axis]);
                }
                box[6]++;
            }
            var edgePoints = new List<float>();
            for (int i = 0; i < welded; i++)
            {
                if (!open[i]) continue;
                float[] box = boxes[Find(i)];
                float dx = box[3] - box[0], dy = box[4] - box[1], dz = box[5] - box[2];
                if (box[6] < 6 || dx * dx + dy * dy + dz * dz > Narrow * Narrow) continue;
                int v = firstOf[i];
                edgePoints.Add(positions[v * 3]); edgePoints.Add(positions[v * 3 + 1]); edgePoints.Add(positions[v * 3 + 2]);
            }
            if (edgePoints.Count == 0) return share;
            var done = new bool[count];
            foreach (int v in cloth)
            {
                if (done[v]) continue;
                done[v] = true;
                float px = positions[v * 3], py = positions[v * 3 + 1], pz = positions[v * 3 + 2];
                float least = Reach * Reach;
                for (int k = 0; k < edgePoints.Count; k += 3)
                {
                    float dx = edgePoints[k] - px, dy = edgePoints[k + 1] - py, dz = edgePoints[k + 2] - pz;
                    float d = dx * dx + dy * dy + dz * dz;
                    if (d < least) least = d;
                }
                float t = 1f - (float)Math.Sqrt(least) / Reach;
                share[v] = t * t * (3f - 2f * t);
            }
            return share;
        }

        /// <summary>How far (m) <see cref="EdgeNearness"/> measures in from an edge; past it a point is 0.</summary>
        public const float EdgeReach = 0.25f;

        /// <summary>
        /// (12-19) How near each point of <paramref name="part"/> lies to that part's own open edges (its hem, a slit's cut, a neck or arm hole):
        /// 1 - distance / <see cref="EdgeReach"/>, at least 0; zeros on every other point. Linear in the distance, so the GPU's interpolation across a
        /// face keeps it a distance. Hacs/Armour reads it (uv1.z) inside cloth over plates: the plates stop a margin short of every edge of the
        /// cloth, as a brigandine's are riveted inside it, its lining showing round them.
        /// </summary>
        public static float[] EdgeNearness(float[] positions, int count, int[] part, float[] into = null)
        {
            float[] near = into ?? new float[count];
            if (part == null || part.Length == 0) return near;
            var ids = new Dictionary<(int, int, int), int>();
            var welded = new int[part.Length];
            var at = new List<int>();
            for (int k = 0; k < part.Length; k++)
            {
                int v = part[k];
                var key = ((int)Math.Round(positions[v * 3] / Weld), (int)Math.Round(positions[v * 3 + 1] / Weld), (int)Math.Round(positions[v * 3 + 2] / Weld));
                if (!ids.TryGetValue(key, out int id)) { id = at.Count; ids[key] = id; at.Add(v); }
                welded[k] = id;
            }
            var edges = new Dictionary<long, int>();
            void Count(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                edges[key] = edges.TryGetValue(key, out int n) ? n + 1 : 1;
            }
            for (int t = 0; t + 2 < part.Length; t += 3)
            {
                int a = welded[t], b = welded[t + 1], c = welded[t + 2];
                if (a == b || b == c || c == a) continue;
                Count(a, b); Count(b, c); Count(c, a);
            }
            var segments = new List<float>();
            foreach (KeyValuePair<long, int> e in edges)
            {
                if (e.Value != 1) continue;
                int a = at[(int)(e.Key >> 32)], b = at[(int)(e.Key & 0xffffffff)];
                for (int i = 0; i < 3; i++) segments.Add(positions[a * 3 + i]);
                for (int i = 0; i < 3; i++) segments.Add(positions[b * 3 + i]);
            }
            var done = new float[at.Count];
            for (int i = 0; i < at.Count; i++)
            {
                int v = at[i];
                float px = positions[v * 3], py = positions[v * 3 + 1], pz = positions[v * 3 + 2];
                float least = EdgeReach * EdgeReach;
                for (int s = 0; s < segments.Count; s += 6)
                {
                    float ax = segments[s], ay = segments[s + 1], az = segments[s + 2];
                    float ex = segments[s + 3] - ax, ey = segments[s + 4] - ay, ez = segments[s + 5] - az;
                    float qx = px - ax, qy = py - ay, qz = pz - az;
                    float along = ex * ex + ey * ey + ez * ez;
                    float u = along > 1e-12f ? Math.Max(0f, Math.Min(1f, (qx * ex + qy * ey + qz * ez) / along)) : 0f;
                    qx -= ex * u; qy -= ey * u; qz -= ez * u;
                    float d = qx * qx + qy * qy + qz * qz;
                    if (d < least) least = d;
                }
                done[i] = 1f - (float)Math.Sqrt(least) / EdgeReach;
            }
            for (int k = 0; k < part.Length; k++) near[part[k]] = done[welded[k]];
            return near;
        }
    }
}
