using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// Decals laid on a baked shell (a helmet's bowl, a shield's face) as geometry a hair off its surface (owner rule D61: the look built the Unity way; the
    /// built-in pipeline has no decal projector, and the baked pieces carry no texture space of their own to paint in). A decal is drawn in a 2D space (a, b)
    /// that a <see cref="Projection"/> carries onto the shell by casting rays at its triangles: <see cref="Planar"/> as a decal projector does (a frame at a
    /// point of the surface, rays along its normal), <see cref="Radial"/> round a vertical axis (a: the arc round the axis at a nominal radius, b: the height),
    /// for seams and rivet rows that run round or up a bowl. Points in the shell's own axes (the JS's: a helmet's head group, +x the face, y up).
    /// </summary>
    public sealed class ShellDecal
    {
        /// <summary>Where (a, b) lands on the shell: the point and the surface's normal there (false: no surface under it).</summary>
        public delegate bool Projection(float a, float b, out Vector3 point, out Vector3 normal);

        private readonly float[] _p;
        private readonly int[] _tris;

        /// <summary>The shell: <paramref name="positions"/> (x, y, z a vertex) and the triangles of it whose three corners <paramref name="keep"/> keeps (null: all).</summary>
        public ShellDecal(float[] positions, int[] indices, Func<int, bool> keep = null)
        {
            _p = positions;
            var tris = new List<int>(indices.Length);
            for (int t = 0; t + 2 < indices.Length; t += 3)
            {
                if (keep != null && !(keep(indices[t]) && keep(indices[t + 1]) && keep(indices[t + 2]))) continue;
                tris.Add(indices[t]); tris.Add(indices[t + 1]); tris.Add(indices[t + 2]);
            }
            _tris = tris.ToArray();
        }

        public int Triangles => _tris.Length / 3;

        private Vector3 P(int v) => new Vector3(_p[v * 3], _p[v * 3 + 1], _p[v * 3 + 2]);

        /// <summary>The nearest hit of the ray on the shell (Moller-Trumbore), its point and the face's normal turned towards the ray's origin.</summary>
        public bool Cast(Vector3 origin, Vector3 dir, out Vector3 point, out Vector3 normal)
        {
            float best = float.MaxValue;
            point = normal = Vector3.zero;
            for (int t = 0; t < _tris.Length; t += 3)
            {
                Vector3 a = P(_tris[t]), b = P(_tris[t + 1]), c = P(_tris[t + 2]);
                Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(dir, e2);
                float det = Vector3.Dot(e1, h);
                if (Math.Abs(det) < 1e-12f) continue;
                float inv = 1f / det;
                Vector3 s = origin - a;
                float u = Vector3.Dot(s, h) * inv;
                if (u < 0 || u > 1) continue;
                Vector3 q = Vector3.Cross(s, e1);
                float w = Vector3.Dot(dir, q) * inv;
                if (w < 0 || u + w > 1) continue;
                float d = Vector3.Dot(e2, q) * inv;
                if (d <= 0 || d >= best) continue;
                best = d;
                normal = Vector3.Cross(e1, e2).normalized;
            }
            if (best == float.MaxValue) return false;
            point = origin + dir * best;
            if (Vector3.Dot(normal, dir) > 0) normal = -normal;
            return true;
        }

        /// <summary>
        /// A decal projector: the surface first met from <paramref name="from"/> along <paramref name="dir"/> is the decal's centre; (a, b) is metres across
        /// (horizontal, to the shell's left seen from outside... a along up x normal) and up its tangent plane there, each point cast back along that normal.
        /// </summary>
        public Projection Planar(Vector3 from, Vector3 dir)
        {
            if (!Cast(from, dir.normalized, out Vector3 centre, out Vector3 n)) return null;
            Vector3 across = Vector3.Cross(Vector3.up, n);
            if (across.sqrMagnitude < 1e-8f) across = Vector3.Cross(Vector3.forward, n);
            across.Normalize();
            Vector3 up = Vector3.Cross(n, across).normalized;
            return (float a, float b, out Vector3 point, out Vector3 normal) =>
                Cast(centre + across * a + up * b + n * 0.2f, -n, out point, out normal);
        }

        /// <summary>Round a vertical axis through (<paramref name="cx"/>, <paramref name="cz"/>): a is the arc at <paramref name="radius"/> from the face (+x) towards +z, b the height; rays cast in to the axis.</summary>
        public Projection Radial(float radius, float cx = 0, float cz = 0)
            => (float a, float b, out Vector3 point, out Vector3 normal) =>
            {
                float th = a / radius;
                var way = new Vector3((float)Math.Cos(th), 0, (float)Math.Sin(th));
                return Cast(new Vector3(cx, b, cz) + way * 1f, -way, out point, out normal);
            };

        // ---- what is laid ------------------------------------------------------------------------------------------------------------------------------

        /// <summary>Decal geometry: points, normals, colours, roughness (0..100), metalness (0..255) and triangles (counter-clockwise from outside), in the shell's axes.</summary>
        public sealed class Mesh
        {
            public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Color32> Colours = new List<Color32>();
            public readonly List<byte> Rough = new List<byte>(), Metal = new List<byte>();
            public readonly List<int> Triangles = new List<int>();
            public int Count => Points.Count;

            public int Add(Vector3 p, Vector3 n, Color32 c, byte rough, byte metal)
            {
                Points.Add(p); Normals.Add(n); Colours.Add(c); Rough.Add(rough); Metal.Add(metal);
                return Points.Count - 1;
            }

            /// <summary>A triangle, wound so its face looks along <paramref name="outward"/>.</summary>
            public void Tri(int a, int b, int c, Vector3 outward)
            {
                Vector3 n = Vector3.Cross(Points[b] - Points[a], Points[c] - Points[a]);
                if (Vector3.Dot(n, outward) >= 0) { Triangles.Add(a); Triangles.Add(b); Triangles.Add(c); }
                else { Triangles.Add(a); Triangles.Add(c); Triangles.Add(b); }
            }
        }

        /// <summary>A stroke along <paramref name="line"/> ((a, b) pairs), <paramref name="width"/> wide, <paramref name="lift"/> off the surface. False where it did not land whole.</summary>
        public static bool Stroke(Mesh into, Projection at, IList<Vector2> line, float width, float lift, Color32 colour, byte rough, byte metal)
        {
            if (at == null || line.Count < 2) return false;
            bool whole = true;
            int prevL = -1, prevR = -1;
            for (int i = 0; i < line.Count; i++)
            {
                Vector2 dir = i == 0 ? line[1] - line[0] : i == line.Count - 1 ? line[i] - line[i - 1] : (line[i + 1] - line[i - 1]);
                dir.Normalize();
                var side = new Vector2(-dir.y, dir.x) * (width / 2);
                // (each end stretched by half the width, so the strokes of a glyph meet)
                Vector2 c = line[i] + (i == 0 ? -dir * (width / 2) : i == line.Count - 1 ? dir * (width / 2) : Vector2.zero);
                if (!at(c.x + side.x, c.y + side.y, out Vector3 pl, out Vector3 nl) || !at(c.x - side.x, c.y - side.y, out Vector3 pr, out Vector3 nr)) { whole = false; prevL = prevR = -1; continue; }
                int l = into.Add(pl + nl * lift, nl, colour, rough, metal), r = into.Add(pr + nr * lift, nr, colour, rough, metal);
                if (prevL >= 0)
                {
                    Vector3 outward = (nl + nr).normalized;
                    into.Tri(prevL, prevR, r, outward);
                    into.Tri(prevL, r, l, outward);
                }
                prevL = l; prevR = r;
            }
            return whole;
        }

        /// <summary>A round boss <paramref name="radius"/> across at (a, b): a rivet's head, domed <paramref name="dome"/> high, its rim <paramref name="lift"/> off the surface.</summary>
        public static bool Boss(Mesh into, Projection at, float a, float b, float radius, float dome, float lift, Color32 colour, byte rough, byte metal, int sides = 8)
        {
            if (at == null || !at(a, b, out Vector3 p0, out Vector3 n0)) return false;
            int centre = into.Add(p0 + n0 * (lift + dome), n0, colour, rough, metal);
            int first = -1, prev = -1;
            for (int s = 0; s < sides; s++)
            {
                double th = 2 * Math.PI * s / sides;
                float da = (float)Math.Cos(th) * radius, db = (float)Math.Sin(th) * radius;
                Vector3 p, n;
                if (!at(a + da, b + db, out p, out n)) { p = p0; n = n0; }
                // (the rim's normal leans out from the boss, so it reads round)
                Vector3 outward = (p - p0).normalized;
                int v = into.Add(p + n * lift, (n * 0.6f + outward * 0.8f).normalized, colour, rough, metal);
                if (prev >= 0) into.Tri(centre, prev, v, n0);
                else first = v;
                prev = v;
            }
            into.Tri(centre, prev, first, n0);
            return true;
        }

        /// <summary>A filled polygon (a fan from its first point: convex shapes), <paramref name="lift"/> off the surface.</summary>
        public static bool Fill(Mesh into, Projection at, IList<Vector2> outline, float lift, Color32 colour, byte rough, byte metal)
        {
            if (at == null || outline.Count < 3) return false;
            var ids = new int[outline.Count];
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < outline.Count; i++)
            {
                if (!at(outline[i].x, outline[i].y, out Vector3 p, out Vector3 n)) return false;
                ids[i] = into.Add(p + n * lift, n, colour, rough, metal);
                sum += n;
            }
            for (int i = 1; i + 1 < ids.Length; i++) into.Tri(ids[0], ids[i], ids[i + 1], sum);
            return true;
        }
    }
}
