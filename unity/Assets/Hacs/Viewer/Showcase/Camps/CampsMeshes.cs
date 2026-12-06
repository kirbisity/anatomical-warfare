using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Camps
{
    /// <summary>
    /// Meshes of the camps' parts from <see cref="CampsLayout"/>: rods (round, tapered, capped), boxes and cloth grids. Built in the JS's axes (right handed) and mirrored once to Unity's (z negated,
    /// every triangle wound the other way), as the viewer does everywhere. A mesh collects parts of one look (a tint, a material) and is one draw.
    /// </summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> _position = new List<Vector3>();
        private readonly List<Vector3> _normal = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<int> _index = new List<int>();

        public int VertexCount => _position.Count;

        private static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        public int Add(Vector3 p, Vector3 n, Vector2 uv) { _position.Add(p); _normal.Add(n); _uv.Add(uv); return _position.Count - 1; }
        public void Tri(int a, int b, int c) { _index.Add(a); _index.Add(b); _index.Add(c); }

        /// <summary>A rod from a to b (JS axes): <paramref name="sides"/> round, radius <paramref name="rb"/> at a and <paramref name="rt"/> at b, capped; u once round, v in 0.6 m tiles along it (the bamboo's tile).</summary>
        public void Rod(double ax, double ay, double az, double bx, double by, double bz, double rb, double rt, int sides)
        {
            Vector3 a = V(ax, ay, az), b = V(bx, by, bz);
            Vector3 w = b - a;
            float length = w.magnitude;
            if (length < 1e-6f) return;
            w /= length;
            Vector3 u = Mathf.Abs(w.y) < 0.9f ? Vector3.Cross(Vector3.up, w).normalized : Vector3.Cross(Vector3.right, w).normalized;
            Vector3 v = Vector3.Cross(w, u);
            // slope of the side: the normal leans toward the narrower end
            float lean = (float)((rb - rt) / length);
            int first = _position.Count;
            for (int k = 0; k <= sides; k++)
            {
                double theta = 2 * Math.PI * k / sides;
                Vector3 radial = u * (float)Math.Cos(theta) + v * (float)Math.Sin(theta);
                Vector3 n = (radial + w * lean).normalized;
                Add(a + radial * (float)rb, n, new Vector2((float)k / sides, 0));
                Add(b + radial * (float)rt, n, new Vector2((float)k / sides, length / 0.6f));
            }
            for (int k = 0; k < sides; k++)
            {
                int b0 = first + k * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                Tri(b0, b1, t0); Tri(b1, t1, t0);
            }
            // the cut ends
            int top = Add(b, w, new Vector2(0.5f, length / 0.6f)), bottom = Add(a, -w, new Vector2(0.5f, 0));
            int ringTop = _position.Count;
            for (int k = 0; k < sides; k++)
            {
                double theta = 2 * Math.PI * k / sides;
                Vector3 radial = u * (float)Math.Cos(theta) + v * (float)Math.Sin(theta);
                Add(b + radial * (float)rt, w, new Vector2(0.5f + 0.5f * (float)Math.Cos(theta), length / 0.6f));
            }
            int ringBottom = _position.Count;
            for (int k = 0; k < sides; k++)
            {
                double theta = 2 * Math.PI * k / sides;
                Vector3 radial = u * (float)Math.Cos(theta) + v * (float)Math.Sin(theta);
                Add(a + radial * (float)rb, -w, new Vector2(0.5f + 0.5f * (float)Math.Cos(theta), 0));
            }
            for (int k = 0; k < sides; k++)
            {
                int n = (k + 1) % sides;
                Tri(top, ringTop + k, ringTop + n);
                Tri(bottom, ringBottom + n, ringBottom + k);
            }
        }

        /// <summary>A box (JS axes): size, centre, and the directions its own x, y and z were turned to (nine numbers).</summary>
        public void Box(double sx, double sy, double sz, double cx, double cy, double cz, double[] axes)
        {
            Vector3 ax = V(axes[0], axes[1], axes[2]), ay = V(axes[3], axes[4], axes[5]), az = V(axes[6], axes[7], axes[8]);
            Vector3 c = V(cx, cy, cz);
            Vector3[] half = { ax * (float)(sx / 2), ay * (float)(sy / 2), az * (float)(sz / 2) };
            // each face: the axis it faces along and its sign; the two others span it (right handed: p, then q = n x p)
            for (int axis = 0; axis < 3; axis++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 n = new[] { ax, ay, az }[axis] * sign;
                    Vector3 p = half[(axis + 1) % 3], q = half[(axis + 2) % 3];
                    // (p x q) points along +axis: wind CCW seen from outside
                    Vector3 centre = c + half[axis] * sign;
                    bool flip = (sign > 0) != true;
                    int i0 = Add(centre - p - q, n, new Vector2(0, 0)), i1 = Add(centre + p - q, n, new Vector2(1, 0)), i2 = Add(centre + p + q, n, new Vector2(1, 1)), i3 = Add(centre - p + q, n, new Vector2(0, 1));
                    if (!flip) { Tri(i0, i1, i2); Tri(i0, i2, i3); }
                    else { Tri(i0, i2, i1); Tri(i0, i3, i2); }
                }
            }
        }

        /// <summary>A grid surface (columns + 1 by rows + 1 points, row j = 0 the bottom) of points <paramref name="point"/>(i, j) in JS axes, uv as the page's: (u(i), j / rows).</summary>
        public void Grid(int columns, int rows, Func<int, int, Vector3> point, Func<int, float> u)
        {
            int first = _position.Count;
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= columns; i++) Add(point(i, j), Vector3.up, new Vector2(u(i), (float)j / rows));
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < columns; i++)
                {
                    int at(int ii, int jj) => first + jj * (columns + 1) + ii;
                    Tri(at(i, j), at(i + 1, j), at(i + 1, j + 1));
                    Tri(at(i, j), at(i + 1, j + 1), at(i, j + 1));
                }
        }

        /// <summary>The mesh in Unity's axes (z mirrored, the windings turned over), its normals as given (the grids' recomputed).</summary>
        public Mesh ToMesh(string name, bool recalculateNormals = false)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (_position.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var p = new Vector3[_position.Count];
            var n = new Vector3[_position.Count];
            for (int i = 0; i < p.Length; i++) { p[i] = new Vector3(_position[i].x, _position[i].y, -_position[i].z); n[i] = new Vector3(_normal[i].x, _normal[i].y, -_normal[i].z); }
            var tris = new int[_index.Count];
            for (int i = 0; i < tris.Length; i += 3) { tris[i] = _index[i]; tris[i + 1] = _index[i + 2]; tris[i + 2] = _index[i + 1]; }
            mesh.vertices = p;
            mesh.normals = n;
            mesh.uv = _uv.ToArray();
            mesh.triangles = tris;
            if (recalculateNormals) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
