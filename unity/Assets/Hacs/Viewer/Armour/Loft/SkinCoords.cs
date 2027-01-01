using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// A bare skin's coordinates in the skin's map made even over his own body. They are measured on the model he is shaped from, and where he is drawn far from it (a woman's chest, a
    /// starved man's collar bones) neighbouring points were moved apart unevenly: a line of the map came out as a zigzag. Each point's coordinates are brought to what its neighbours'
    /// say of it, by the slope of the map over the skin there, so an even stretch stays as it is. With them, that slope at each point: how the map lies on the skin, smooth over its
    /// triangles, by which a height in the map tilts the light (HacsUrpForward.hlsl, HacsSkinRelief). Plain arrays, in the simulation's axes; no UnityEngine.
    /// </summary>
    public static class SkinCoords
    {
        private const int Times = 12;

        /// <summary>Evens <paramref name="uvs"/> in place where <paramref name="skin"/>; returns, four a vertex, the way (1/m) the map's first coordinate climbs over the skin, and how
        /// many times faster the second climbs, a quarter turn on about the normal (under 0: the other way).</summary>
        public static float[] Even(int vertices, float[] positions, float[] normals, int[] indices, bool[] skin, float[] uvs)
        {
            // one point for the copies a seam or a hard edge made of it, a part's own
            var point = new int[vertices];
            var known = new Dictionary<(int, int, int, int), int>();
            var held = new bool[vertices];
            int points = 0;
            for (int v = 0; v < vertices; v++)
            {
                point[v] = -1;
                if (!skin[v]) continue;
                double x = uvs[v * 2] * FitFinishTables.DetailWidth, y = uvs[v * 2 + 1] * FitFinishTables.DetailHeight;
                int tile = TileOf(x, y);
                if (tile < 0) continue;
                var key = (tile, (int)Math.Round(positions[v * 3] * 1e5), (int)Math.Round(positions[v * 3 + 1] * 1e5), (int)Math.Round(positions[v * 3 + 2] * 1e5));
                if (!known.TryGetValue(key, out point[v])) known.Add(key, point[v] = points++);
                double round = (x - FitFinishTables.TileX[tile] - FitFinishTables.DetailGutter - 0.5) / (FitFinishTables.TileW[tile] - 2 * FitFinishTables.DetailGutter - 1);
                held[v] = round < 1e-3 || round > 1 - 1e-3;
            }
            var triangles = new List<int>();
            var sides = new Dictionary<(int, int), int>();
            for (int t = 0; t < indices.Length; t += 3)
            {
                int a = indices[t], b = indices[t + 1], c = indices[t + 2];
                if (point[a] < 0 || point[b] < 0 || point[c] < 0) continue;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                Side(a, b); Side(b, c); Side(c, a);
            }
            void Side(int a, int b)
            {
                var side = (Math.Min(point[a], point[b]), Math.Max(point[a], point[b]));
                sides[side] = sides.TryGetValue(side, out int n) ? n + 1 : 1;
            }
            var edge = new bool[points];
            foreach (KeyValuePair<(int, int), int> side in sides) if (side.Value == 1) edge[side.Key.Item1] = edge[side.Key.Item2] = true;
            var slope = new double[points * 6];
            var weight = new double[points];
            var move = new double[points * 2];
            var count = new int[points];
            for (int time = 0; time < Times; time++)
            {
                Slopes(positions, uvs, triangles, point, slope, weight);
                Array.Clear(move, 0, move.Length);
                Array.Clear(count, 0, count.Length);
                for (int t = 0; t < triangles.Count; t += 3)
                    for (int k = 0; k < 3; k++) { Pull(triangles[t + k], triangles[t + (k + 1) % 3]); Pull(triangles[t + (k + 1) % 3], triangles[t + k]); }
                for (int v = 0; v < vertices; v++)
                {
                    int p = point[v];
                    if (p < 0 || count[p] == 0) continue;
                    // (the line where a part's map closes stays on it)
                    if (!held[v]) uvs[v * 2] += (float)(0.5 * move[p * 2] / count[p]);
                    uvs[v * 2 + 1] += (float)(0.5 * move[p * 2 + 1] / count[p]);
                }
            }
            void Pull(int v, int by)
            {
                int p = point[v], q = point[by];
                // (a border's point goes by its border alone, or it would creep inward)
                if (edge[p] && sides[(Math.Min(p, q), Math.Max(p, q))] != 1) return;
                double dx = positions[by * 3] - positions[v * 3], dy = positions[by * 3 + 1] - positions[v * 3 + 1], dz = positions[by * 3 + 2] - positions[v * 3 + 2];
                for (int c = 0; c < 2; c++)
                {
                    int i = p * 6 + c * 3, j = q * 6 + c * 3;
                    move[p * 2 + c] += uvs[by * 2 + c] - uvs[v * 2 + c] - ((slope[i] + slope[j]) * dx + (slope[i + 1] + slope[j + 1]) * dy + (slope[i + 2] + slope[j + 2]) * dz) / 2;
                }
                count[p]++;
            }
            Slopes(positions, uvs, triangles, point, slope, weight);
            var lies = new float[vertices * 4];
            for (int v = 0; v < vertices; v++)
            {
                int i = point[v] * 6;
                if (i < 0) continue;
                double nx = normals[v * 3], ny = normals[v * 3 + 1], nz = normals[v * 3 + 2], x = slope[i], y = slope[i + 1], z = slope[i + 2];
                double ox = ny * z - nz * y, oy = nz * x - nx * z, oz = nx * y - ny * x, o = ox * ox + oy * oy + oz * oz;
                lies[v * 4] = (float)x; lies[v * 4 + 1] = (float)y; lies[v * 4 + 2] = (float)z;
                lies[v * 4 + 3] = o > 1e-9 ? (float)Math.Max(-8, Math.Min(8, (slope[i + 3] * ox + slope[i + 4] * oy + slope[i + 5] * oz) / o)) : 0;
            }
            return lies;
        }

        private static int TileOf(double x, double y)
        {
            for (int t = 0; t < FitFinishTables.TileNames.Length; t++)
                if (x >= FitFinishTables.TileX[t] && x < FitFinishTables.TileX[t] + FitFinishTables.TileW[t] && y >= FitFinishTables.TileY[t] && y < FitFinishTables.TileY[t] + FitFinishTables.TileH[t]) return t;
            return -1;
        }

        /// <summary>Each point's two slopes of the map (1/m), its triangles' by their areas.</summary>
        private static void Slopes(float[] at, float[] uvs, List<int> triangles, int[] point, double[] slope, double[] weight)
        {
            Array.Clear(slope, 0, slope.Length);
            Array.Clear(weight, 0, weight.Length);
            for (int t = 0; t < triangles.Count; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                double x1 = at[b * 3] - at[a * 3], y1 = at[b * 3 + 1] - at[a * 3 + 1], z1 = at[b * 3 + 2] - at[a * 3 + 2], x2 = at[c * 3] - at[a * 3], y2 = at[c * 3 + 1] - at[a * 3 + 1], z2 = at[c * 3 + 2] - at[a * 3 + 2];
                double nx = y1 * z2 - z1 * y2, ny = z1 * x2 - x1 * z2, nz = x1 * y2 - y1 * x2, area = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (area < 1e-10) continue;
                // (the gradient of what climbs by d1 and d2 along the two sides is (d1 side2 x n + d2 n x side1) / n.n; times the area)
                double px = y2 * nz - z2 * ny, py = z2 * nx - x2 * nz, pz = x2 * ny - y2 * nx, qx = ny * z1 - nz * y1, qy = nz * x1 - nx * z1, qz = nx * y1 - ny * x1;
                for (int k = 0; k < 2; k++)
                {
                    double d1 = (uvs[b * 2 + k] - uvs[a * 2 + k]) / area, d2 = (uvs[c * 2 + k] - uvs[a * 2 + k]) / area, gx = d1 * px + d2 * qx, gy = d1 * py + d2 * qy, gz = d1 * pz + d2 * qz;
                    for (int corner = 0; corner < 3; corner++)
                    {
                        int i = point[triangles[t + corner]] * 6 + k * 3;
                        slope[i] += gx; slope[i + 1] += gy; slope[i + 2] += gz;
                    }
                }
                weight[point[a]] += area; weight[point[b]] += area; weight[point[c]] += area;
            }
            for (int p = 0; p < weight.Length; p++) if (weight[p] > 0) for (int k = 0; k < 6; k++) slope[p * 6 + k] /= weight[p];
        }
    }
}
