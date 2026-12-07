using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Colosseum
{
    /// <summary>
    /// The muscle relief of a bare body drawn out (slice V3d). The men's skin is the page's modelled body (<see cref="BaseBody"/>), which carries its pectorals, belly,
    /// shoulders and limbs' masses as shallow forms; under the awning's soft light and the skin's scatter they read as a smooth doll. Nothing is added to the model:
    /// the forms it has are sharpened, as a sculptor's raking light does. Each skin vertex's normal is pushed away from the normal of the surface smoothed over a
    /// few centimetres (an unsharp mask of the normals), and its height over that smoothed surface (m: a muscle's belly up, the furrow between two down) is written
    /// to the vertex colour's alpha for the shader's shade in the furrows (<c>_HacsRelief</c>, HacsUrpForward.hlsl). Geometry, weights and silhouettes are untouched.
    /// </summary>
    public static class SkinRelief
    {
        /// <summary>The height (m) the alpha's whole range stands for, either way of 0.5.</summary>
        public const float HeightRange = 0.008f;

        /// <summary>
        /// Sharpen the vertices of <paramref name="mesh"/> that the triangles of <paramref name="submesh"/> use. <paramref name="gain"/>: how many times the normal's
        /// departure from the smoothed one is added; <paramref name="passes"/>: the smoothing's passes (each about an edge's length wider).
        /// Returns how many vertices were changed.
        /// </summary>
        /// <paramref name="neck"/>: the relief fades in over this many metres under the skin's highest point (the neck's top, the mesh standing as it was made), 0 for none.
        public static int Sharpen(Mesh mesh, int submesh, float gain, int passes, float neck = 0f)
        {
            if (mesh == null || submesh < 0 || submesh >= mesh.subMeshCount || passes < 1) return 0;
            Vector3[] points = mesh.vertices, normals = mesh.normals;
            Color[] paint = mesh.colors;
            int[] triangles = mesh.GetTriangles(submesh);
            if (normals.Length != points.Length || triangles.Length == 0) return 0;
            if (paint.Length != points.Length) { paint = new Color[points.Length]; for (int v = 0; v < paint.Length; v++) paint[v] = Color.white; }

            // the vertices that share a place are one point of the surface (the loft's seams double them)
            var placed = new Dictionary<Vector3Int, int>();
            var point = new int[points.Length];
            for (int v = 0; v < point.Length; v++) point[v] = -1;
            var at = new List<Vector3>();
            var normal = new List<Vector3>();
            foreach (int v in triangles)
            {
                if (point[v] >= 0) continue;
                var key = new Vector3Int(Mathf.RoundToInt(points[v].x * 20000f), Mathf.RoundToInt(points[v].y * 20000f), Mathf.RoundToInt(points[v].z * 20000f));
                if (!placed.TryGetValue(key, out int p)) { p = at.Count; placed.Add(key, p); at.Add(points[v]); normal.Add(Vector3.zero); }
                point[v] = p;
                normal[p] += normals[v];
            }
            int count = at.Count;
            var edges = new HashSet<long>();
            var near = new List<int>[count];
            for (int p = 0; p < count; p++) { near[p] = new List<int>(8); normal[p] = normal[p].normalized; }
            void Edge(int a, int b)
            {
                if (a == b) return;
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (!edges.Add(key)) return;
                near[a].Add(b); near[b].Add(a);
            }
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int a = point[triangles[t]], b = point[triangles[t + 1]], c = point[triangles[t + 2]];
                Edge(a, b); Edge(b, c); Edge(c, a);
            }

            // the surface smoothed: its points and its normals, each pass the mean of a point and its neighbours
            var smoothAt = at.ToArray();
            var smoothNormal = normal.ToArray();
            var nextAt = new Vector3[count];
            var nextNormal = new Vector3[count];
            for (int pass = 0; pass < passes; pass++)
            {
                for (int p = 0; p < count; p++)
                {
                    Vector3 sumAt = smoothAt[p], sumNormal = smoothNormal[p];
                    List<int> list = near[p];
                    for (int k = 0; k < list.Count; k++) { sumAt += smoothAt[list[k]]; sumNormal += smoothNormal[list[k]]; }
                    nextAt[p] = sumAt / (list.Count + 1);
                    nextNormal[p] = sumNormal.sqrMagnitude > 1e-12f ? sumNormal.normalized : smoothNormal[p];
                }
                (smoothAt, nextAt) = (nextAt, smoothAt);
                (smoothNormal, nextNormal) = (nextNormal, smoothNormal);
            }

            // the height over the smoothed surface; smoothing draws a round limb's surface inward by about the same all round it (more on a thin limb), so the
            // height that says belly or furrow is the one over the neighbourhood's own mean height
            var height = new float[count];
            for (int p = 0; p < count; p++) height[p] = Vector3.Dot(smoothNormal[p], at[p] - smoothAt[p]);
            var around = (float[])height.Clone();
            var nextAround = new float[count];
            for (int pass = 0; pass < passes; pass++)
            {
                for (int p = 0; p < count; p++)
                {
                    float sum = around[p];
                    List<int> list = near[p];
                    for (int k = 0; k < list.Count; k++) sum += around[list[k]];
                    nextAround[p] = sum / (list.Count + 1);
                }
                (around, nextAround) = (nextAround, around);
            }

            float top = float.NegativeInfinity;
            for (int p = 0; p < count; p++) top = Mathf.Max(top, at[p].y);
            int changed = 0;
            for (int v = 0; v < points.Length; v++)
            {
                int p = point[v];
                if (p < 0) continue;
                // (the neck's top is the skin's rim against the head: its ring of vertices has no neighbours beyond, so its "furrow" is the mesh's edge, not a muscle's)
                float share = neck > 0f ? Mathf.SmoothStep(0f, 1f, (top - at[p].y) / neck) : 1f;
                Vector3 sharp = normal[p] + gain * share * (normal[p] - smoothNormal[p]);
                // (never past a right angle from the surface's own normal: a sharpened normal still faces out)
                if (sharp.sqrMagnitude < 1e-10f || Vector3.Dot(sharp.normalized, normal[p]) < 0.35f) sharp = Vector3.Lerp(sharp.normalized, normal[p], 0.6f);
                normals[v] = sharp.normalized;
                paint[v].a = Mathf.Clamp01(0.5f + 0.5f * share * (height[p] - around[p]) / HeightRange);
                changed++;
            }
            mesh.normals = normals;
            mesh.colors = paint;
            return changed;
        }
    }
}
