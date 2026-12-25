using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// Rigid machine parts built from stock solids (tubes, drums, rings, balls, rounded boxes), each with its colour and finish a vertex, as the
    /// weapons' <c>Hacs/Props</c> material reads them (colour, alpha 0: not the side's; uv0: smoothness, metal). Built in the JS's axes (a bone's frame:
    /// x forward, y along the bone; or a robot dog's: x forward, y up, z left), then made a Unity mesh mirrored in z with each triangle wound the other
    /// way, as the hands and feet are (HandsFeetRenderer's Accumulator), so it is placed with the same matrix. Plain arrays until <see cref="Make"/>:
    /// built and checked without a graphics device.
    /// </summary>
    public sealed class MachineParts
    {
        /// <summary>A surface: colour 0xrrggbb, smoothness and metal (0..1).</summary>
        public readonly struct Finish
        {
            public readonly Color32 Colour;
            public readonly float Smooth, Metal;
            public Finish(int hex, float smooth, float metal)
            {
                Colour = new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 0);
                Smooth = smooth;
                Metal = metal;
            }
        }

        public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<Color32> Colours = new List<Color32>();
        public readonly List<Vector2> Finishes = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();

        public int VertexCount => Points.Count;

        /// <summary>The parts' bounds (JS axes).</summary>
        public Bounds BoundsJs()
        {
            if (Points.Count == 0) return new Bounds();
            var b = new Bounds(Points[0], Vector3.zero);
            foreach (Vector3 p in Points) b.Encapsulate(p);
            return b;
        }

        private void Vertex(in Matrix4x4 m, Vector3 p, Vector3 n, in Finish f)
        {
            Points.Add(m.MultiplyPoint3x4(p));
            // (normals by the inverse transpose: a squashed tube's sides lean as its surface does)
            Vector3 nn = m.inverse.transpose.MultiplyVector(n);
            Normals.Add(nn.sqrMagnitude > 1e-12f ? nn.normalized : n);
            Colours.Add(f.Colour);
            Finishes.Add(new Vector2(f.Smooth, f.Metal));
        }

        // (triangles counter-clockwise seen from outside, as three.js winds them; Make turns them for Unity's mirrored axes)
        private void Tri(int a, int b, int c) { Triangles.Add(a); Triangles.Add(b); Triangles.Add(c); }

        /// <summary>
        /// A tube along y from y0 (radius r0) to y1 (r1), <paramref name="sides"/> sided (a flat face forward), squashed by sx and sz, capped; placed by
        /// <paramref name="place"/> (identity: in the part's own frame). Smooth round its sides.
        /// </summary>
        public void Tube(in Finish f, float r0, float r1, float y0, float y1, int sides = 16, float sx = 1, float sz = 1, Matrix4x4? place = null, bool caps = true)
        {
            Matrix4x4 m = (place ?? Matrix4x4.identity) * Matrix4x4.Scale(new Vector3(sx, 1, sz));
            float turn = Mathf.PI / sides;
            float slope = (r0 - r1) / Mathf.Max(1e-6f, Mathf.Abs(y1 - y0)) * Mathf.Sign(y1 - y0);
            int first = Points.Count;
            for (int k = 0; k <= sides; k++)
            {
                float a = turn + k * 2 * Mathf.PI / sides;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                Vector3 n = new Vector3(c, slope, s).normalized;
                Vertex(m, new Vector3(c * r0, y0, s * r0), n, f);
                Vertex(m, new Vector3(c * r1, y1, s * r1), n, f);
            }
            for (int k = 0; k < sides; k++)
            {
                int a = first + k * 2, b = a + 1, c2 = a + 2, d = a + 3;
                // (outward with y up: a (low), c2 (low next), b (high))
                if (y1 > y0) { Tri(a, b, c2); Tri(c2, b, d); }
                else { Tri(a, c2, b); Tri(c2, d, b); }
            }
            if (!caps) return;
            Cap(m, f, r0, y0, sides, turn, y0 < y1 ? -1 : 1);
            Cap(m, f, r1, y1, sides, turn, y1 > y0 ? 1 : -1);
        }

        private void Cap(in Matrix4x4 m, in Finish f, float r, float y, int sides, float turn, int facing)
        {
            if (r <= 0) return;
            int centre = Points.Count;
            var n = new Vector3(0, facing, 0);
            Vertex(m, new Vector3(0, y, 0), n, f);
            for (int k = 0; k <= sides; k++)
            {
                float a = turn + k * 2 * Mathf.PI / sides;
                Vertex(m, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), n, f);
            }
            for (int k = 0; k < sides; k++)
            {
                if (facing > 0) Tri(centre, centre + 2 + k, centre + 1 + k);
                else Tri(centre, centre + 1 + k, centre + 2 + k);
            }
        }

        /// <summary>A drum (a motor, a disc) of radius r, <paramref name="thick"/> long, at <paramref name="at"/>, its axis along z (across a limb) or x or y.</summary>
        public void Drum(in Finish f, float r, float thick, Vector3 at, char axis = 'z', int sides = 20)
        {
            Quaternion q = axis == 'z' ? Quaternion.Euler(90, 0, 0) : axis == 'x' ? Quaternion.Euler(0, 0, 90) : Quaternion.identity;
            Tube(f, r, r, -thick / 2, thick / 2, sides, 1, 1, Matrix4x4.TRS(at, q, Vector3.one));
        }

        /// <summary>A ring round the y axis at height y (a seam, a collar), its tube <paramref name="thick"/> in radius.</summary>
        public void Ring(in Finish f, float r, float thick, float y, int around = 24, int tube = 6, Matrix4x4? place = null)
        {
            Matrix4x4 m = (place ?? Matrix4x4.identity) * Matrix4x4.Translate(new Vector3(0, y, 0));
            int first = Points.Count;
            for (int i = 0; i <= around; i++)
            {
                float u = i * 2 * Mathf.PI / around;
                var centre = new Vector3(Mathf.Cos(u) * r, 0, Mathf.Sin(u) * r);
                var outward = new Vector3(Mathf.Cos(u), 0, Mathf.Sin(u));
                for (int j = 0; j <= tube; j++)
                {
                    float v = j * 2 * Mathf.PI / tube;
                    Vector3 n = outward * Mathf.Cos(v) + Vector3.up * Mathf.Sin(v);
                    Vertex(m, centre + n * thick, n, f);
                }
            }
            for (int i = 0; i < around; i++)
                for (int j = 0; j < tube; j++)
                {
                    int a = first + i * (tube + 1) + j, b = a + tube + 1;
                    Tri(a, a + 1, b);
                    Tri(b, a + 1, b + 1);
                }
        }

        /// <summary>A ball of radius r at <paramref name="at"/>, scaled (an ellipsoid), or a dome (its upper half) where <paramref name="dome"/>.</summary>
        public void Ball(in Finish f, float r, Vector3 at, Vector3? scale = null, bool dome = false, Quaternion? turn = null, int around = 18, int rows = 12)
        {
            Matrix4x4 m = Matrix4x4.TRS(at, turn ?? Quaternion.identity, (scale ?? Vector3.one) * r);
            int first = Points.Count;
            int lastRow = dome ? rows / 2 : rows;
            for (int j = 0; j <= lastRow; j++)
            {
                float v = j * Mathf.PI / rows;
                for (int i = 0; i <= around; i++)
                {
                    float u = i * 2 * Mathf.PI / around;
                    var n = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                    Vertex(m, n, n, f);
                }
            }
            for (int j = 0; j < lastRow; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = first + j * (around + 1) + i, b = a + around + 1;
                    Tri(a, a + 1, b);
                    Tri(b, a + 1, b + 1);
                }
        }

        /// <summary>A box of <paramref name="size"/> at <paramref name="at"/>, turned by <paramref name="turn"/>, its edges bevelled by <paramref name="bevel"/> (a share of its least side).</summary>
        public void Box(in Finish f, Vector3 size, Vector3 at, Quaternion? turn = null, float bevel = 0.18f)
        {
            Matrix4x4 m = Matrix4x4.TRS(at, turn ?? Quaternion.identity, Vector3.one);
            Vector3 h = size / 2;
            float b = Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * Mathf.Clamp01(bevel);
            // Six faces inset by the bevel, each a quad; the bevels' strips and corners close it (a chamfered box: its edges catch the light).
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int a = 0; a < 3; a++)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 n = axes[a] * s;
                    Vector3 u = axes[(a + 1) % 3], v = axes[(a + 2) % 3];
                    float hu = Vector3.Dot(h, u) - b, hv = Vector3.Dot(h, v) - b, hn = Vector3.Dot(h, axes[a]);
                    Vector3 c = n * hn;
                    Quad(m, f, n, c - u * hu - v * hv, c + u * hu - v * hv, c + u * hu + v * hv, c - u * hu + v * hv);
                }
            if (b <= 0) return;
            // the twelve edge strips
            for (int a = 0; a < 3; a++)
            {
                Vector3 along = axes[a], p = axes[(a + 1) % 3], q = axes[(a + 2) % 3];
                float ha = Vector3.Dot(h, along) - b, hp = Vector3.Dot(h, p), hq = Vector3.Dot(h, q);
                for (int sp = -1; sp <= 1; sp += 2)
                    for (int sq = -1; sq <= 1; sq += 2)
                    {
                        Vector3 n = (p * sp + q * sq).normalized;
                        Vector3 e1 = p * sp * hp + q * sq * (hq - b), e2 = p * sp * (hp - b) + q * sq * hq;
                        Quad(m, f, n, e1 - along * ha, e1 + along * ha, e2 + along * ha, e2 - along * ha);
                    }
            }
            // the eight corners
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        var a1 = new Vector3(sx * h.x, sy * (h.y - b), sz * (h.z - b));
                        var a2 = new Vector3(sx * (h.x - b), sy * h.y, sz * (h.z - b));
                        var a3 = new Vector3(sx * (h.x - b), sy * (h.y - b), sz * h.z);
                        Vector3 n = new Vector3(sx, sy, sz).normalized;
                        int first = Points.Count;
                        Vertex(m, a1, n, f); Vertex(m, a2, n, f); Vertex(m, a3, n, f);
                        if (Vector3.Dot(Vector3.Cross(a2 - a1, a3 - a1), n) > 0) Tri(first, first + 1, first + 2);
                        else Tri(first, first + 2, first + 1);
                    }
        }

        // A quad (four corners in order round it), wound outward along n.
        private void Quad(in Matrix4x4 m, in Finish f, Vector3 n, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int first = Points.Count;
            Vertex(m, a, n, f); Vertex(m, b, n, f); Vertex(m, c, n, f); Vertex(m, d, n, f);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0) { Tri(first, first + 1, first + 2); Tri(first, first + 2, first + 3); }
            else { Tri(first, first + 2, first + 1); Tri(first, first + 3, first + 2); }
        }

        /// <summary>
        /// A strip of a surface between two polylines of equal length (a laced row of a curved plate): quads from <paramref name="top"/> down to
        /// <paramref name="bottom"/>, their front the way (top to bottom) x (along the line) points (or its opposite, <paramref name="flip"/>), flat-lit;
        /// <paramref name="both"/> adds the back, wound and lit the other way (an open plate seen from either side).
        /// </summary>
        public void Band(in Finish f, IList<Vector3> top, IList<Vector3> bottom, bool flip = false, bool both = true)
        {
            Matrix4x4 m = Matrix4x4.identity;
            for (int i = 0; i + 1 < top.Count && i + 1 < bottom.Count; i++)
            {
                Vector3 t0 = top[i], t1 = top[i + 1], b0 = bottom[i], b1 = bottom[i + 1];
                Vector3 n = Vector3.Cross(b0 - t0, t1 - t0);
                if (n.sqrMagnitude < 1e-14f) n = Vector3.Cross(b1 - t1, t1 - t0);
                if (n.sqrMagnitude < 1e-14f) continue;
                n.Normalize();
                if (flip) n = -n;
                int first = Points.Count;
                Vertex(m, t0, n, f); Vertex(m, b0, n, f); Vertex(m, b1, n, f); Vertex(m, t1, n, f);
                // (the front: t0, b0, t1 as the cross product takes it, turned over where flipped)
                if (!flip) { Tri(first, first + 1, first + 3); Tri(first + 3, first + 1, first + 2); }
                else { Tri(first, first + 3, first + 1); Tri(first + 3, first + 2, first + 1); }
                if (!both) continue;
                int back = Points.Count;
                Vertex(m, t0, -n, f); Vertex(m, b0, -n, f); Vertex(m, b1, -n, f); Vertex(m, t1, -n, f);
                if (!flip) { Tri(back, back + 3, back + 1); Tri(back + 3, back + 2, back + 1); }
                else { Tri(back, back + 1, back + 3); Tri(back + 3, back + 1, back + 2); }
            }
        }

        /// <summary>A link from <paramref name="from"/> to <paramref name="to"/> (a strut, a leg's tube): radius r at the start, r * ends at the end.</summary>
        public void Link(in Finish f, Vector3 from, Vector3 to, float r, float ends = 1, int sides = 12)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-6f) return;
            Tube(f, r, r * ends, 0, length, sides, 1, 1, Matrix4x4.TRS(from, Quaternion.FromToRotation(Vector3.up, d / length), Vector3.one));
        }

        /// <summary>Every triangle's winding agrees with its vertices' normals (outward), for the tests.</summary>
        public int Inverted()
        {
            int bad = 0;
            for (int t = 0; t < Triangles.Count; t += 3)
            {
                Vector3 a = Points[Triangles[t]], b = Points[Triangles[t + 1]], c = Points[Triangles[t + 2]];
                Vector3 face = Vector3.Cross(b - a, c - a);
                if (face.sqrMagnitude < 1e-14f) continue;
                Vector3 n = Normals[Triangles[t]] + Normals[Triangles[t + 1]] + Normals[Triangles[t + 2]];
                if (Vector3.Dot(face, n) < 0) bad++;
            }
            return bad;
        }

        /// <summary>The parts as one Unity mesh: mirrored in z, each triangle wound the other way (the JS's axes into Unity's), one submesh.</summary>
        public Mesh Make(string name)
        {
            var points = new List<Vector3>(Points.Count);
            var normals = new List<Vector3>(Normals.Count);
            foreach (Vector3 p in Points) points.Add(new Vector3(p.x, p.y, Hacs.Sim.SimSpace.Z(p.z)));
            foreach (Vector3 n in Normals) normals.Add(new Vector3(n.x, n.y, Hacs.Sim.SimSpace.Z(n.z)));
            var triangles = new int[Triangles.Count];
            for (int t = 0; t < Triangles.Count; t += 3)
            {
                triangles[t] = Triangles[t];
                triangles[t + 1] = Triangles[t + SimDrawn.B];
                triangles[t + 2] = Triangles[t + SimDrawn.C];
            }
            var mesh = new Mesh { name = name, indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetColors(LookColor.ToLinear(Colours));
            mesh.SetUVs(0, Finishes);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
