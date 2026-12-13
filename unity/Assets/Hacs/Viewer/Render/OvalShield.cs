using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The late Roman oval shield as the page paints it (src/weaponview.js ovalShield, LATE_SHIELDS.oval): a board dished about an upright axis behind it,
    /// cut to its oval from a painted canvas (alphaTest), the field in the wearer's colour, a pale border inside the rawhide edge, and the device: a ring
    /// round the boss with eight rays out from it. The weapon bake keeps only the canvas' first fill and none of its alpha, so the baked face is the
    /// whole uncut rectangle in one colour: the square plane seen behind the oval (Fable review 1, B #1). Here the face is cut to the oval in the mesh
    /// itself and the device is geometry laid a hair in front of it (the viewer's prop meshes carry no textures); the baked boss and rim are kept as
    /// they are. The back is the bare board. The board's size and dish are read off the baked face, so SHIELDS.oval stays the one source.
    /// Checked against reference-images armour/roman (late Roman painted oval shields: a coloured field, a pale ring and rays round the boss).
    /// In the JS axes (z not mirrored), facing +z, as a baked entry is; <see cref="WeaponMeshes.Make"/> mirrors it.
    /// </summary>
    public static class OvalShield
    {
        public const string Key = "oval";

        // the field: white with alpha 255 (the side's colour, the wearer's paint, multiplies it); the painted device in its own colours
        private static readonly Color32 Field = new Color32(255, 255, 255, 255), Pale = new Color32(0xe2, 0xd6, 0xb4, 0), Edge = new Color32(0x8a, 0x6a, 0x44, 0),
            Board = new Color32(0x6b, 0x52, 0x38, 0);

        private const float Paint = 0.0015f;
        private const int Rays = 8;

        /// <summary>The baked face: the leading run of vertices tinted by the side (alpha 255), the uncut painted rectangle.</summary>
        public static int FaceVertices(WeaponMeshFile.Entry e)
        {
            int n = 0;
            while (n < e.Vertices && e.Rgba[n * 4 + 3] == 255) n++;
            return n;
        }

        /// <summary>The board off a baked oval: its height, its width across the dish, the dish's radius.</summary>
        public static void Measure(WeaponMeshFile.Entry e, out float height, out float width, out float radius)
        {
            int face = FaceVertices(e);
            float minY = float.MaxValue, maxY = float.MinValue, maxX = 0, minZ = 0;
            for (int i = 0; i < face; i++)
            {
                minY = Math.Min(minY, e.Positions[i * 3 + 1]);
                maxY = Math.Max(maxY, e.Positions[i * 3 + 1]);
                maxX = Math.Max(maxX, Math.Abs(e.Positions[i * 3]));
                minZ = Math.Min(minZ, e.Positions[i * 3 + 2]);
            }
            height = maxY - minY;
            float sag = -minZ;
            radius = sag > 1e-5f ? (maxX * maxX + sag * sag) / (2 * sag) : 100f;
            float half = (float)Math.Asin(Math.Min(1.0, maxX / radius));
            width = 2 * radius * half;
        }

        private sealed class Builder
        {
            public readonly List<Vector3> P = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Color32> C = new List<Color32>();
            public readonly List<byte> Smooth = new List<byte>(), Metal = new List<byte>();
            public readonly List<int> I = new List<int>();
            public float Width, Height, Radius;

            /// <summary>The painting's point (x across 0..1 from the left, y down 0..1 from the top) on the dished board, lifted <paramref name="lift"/>.</summary>
            public int Vertex(float x, float y, float lift, Color32 colour, bool back = false, byte smooth = 77, byte metal = 0)
            {
                float theta = (x - 0.5f) * Width / Radius;
                var n = new Vector3((float)Math.Sin(theta), 0, (float)Math.Cos(theta));
                float r = Radius + lift;
                P.Add(new Vector3(r * n.x, Height / 2 - y * Height, r * n.z - Radius));
                N.Add(back ? -n : n);
                C.Add(colour);
                Smooth.Add(smooth);
                Metal.Add(metal);
                return P.Count - 1;
            }

            /// <summary>A triangle wound to face +z (or -z for the back).</summary>
            public void Face(int a, int b, int c, bool back = false)
            {
                Vector3 n = Vector3.Cross(P[b] - P[a], P[c] - P[a]);
                if ((n.z >= 0) != back) { I.Add(a); I.Add(b); I.Add(c); }
                else { I.Add(a); I.Add(c); I.Add(b); }
            }

            /// <summary>A quad strip between two rings of vertices (closed).</summary>
            public void Band(int[] outer, int[] inner, bool back = false)
            {
                int n = outer.Length;
                for (int k = 0; k < n; k++)
                {
                    int k2 = (k + 1) % n;
                    Face(outer[k], outer[k2], inner[k2], back);
                    Face(outer[k], inner[k2], inner[k], back);
                }
            }
        }

        /// <summary>The painted oval's point at angle <paramref name="a"/>, <paramref name="inset"/> in from the edge (in widths, the canvas' way).</summary>
        private static Vector2 OnOval(float a, float inset, float aspect) =>
            new Vector2(0.5f + (0.5f - inset) * (float)Math.Cos(a), 0.5f + (0.5f - inset) * (float)Math.Sin(a));

        /// <summary>A point given in widths from the centre (the canvas' pixels over w) in the painting's 0..1 units.</summary>
        private static Vector2 FromCentre(float px, float py, float aspect) => new Vector2(0.5f + px, 0.5f + py / aspect);

        public static WeaponMeshFile.Entry Make(WeaponMeshFile.Entry baked)
        {
            Measure(baked, out float height, out float width, out float radius);
            var b = new Builder { Height = height, Width = width, Radius = radius };
            float aspect = height / width;
            const int segments = 64, rings = 6;
            // the board, front (the field) and back (bare wood): rings of the oval out from the boss
            foreach (bool back in new[] { false, true })
            {
                int centre = b.Vertex(0.5f, 0.5f, back ? -0.002f : 0, back ? Board : Field, back, back ? (byte)40 : (byte)77);
                int[] prev = null;
                for (int r = 1; r <= rings; r++)
                {
                    float s = r / (float)rings;
                    var ring = new int[segments];
                    for (int k = 0; k < segments; k++)
                    {
                        float a = k * 2 * Mathf.PI / segments;
                        ring[k] = b.Vertex(0.5f + 0.5f * s * Mathf.Cos(a), 0.5f + 0.5f * s * Mathf.Sin(a), back ? -0.002f : 0, back ? Board : Field, back, back ? (byte)40 : (byte)77);
                    }
                    if (prev == null) for (int k = 0; k < segments; k++) b.Face(centre, ring[k], ring[(k + 1) % segments], back);
                    else b.Band(prev, ring, back);
                    prev = ring;
                }
            }
            // the rawhide edge (the canvas' 0.04 w stroke on the outline: its inner half shows) and the pale border inside it (0.02 w at 0.07 in)
            OvalBand(b, 0f, 0.02f, Edge, segments, aspect);
            OvalBand(b, 0.06f, 0.08f, Pale, segments, aspect);
            // the device: a ring of 0.17 w round the boss (0.025 w wide) and eight rays from 0.19 w to 0.36 w
            var outer = new int[segments];
            var inner = new int[segments];
            for (int k = 0; k < segments; k++)
            {
                float a = k * 2 * Mathf.PI / segments;
                Vector2 o = FromCentre((0.17f + 0.0125f) * Mathf.Cos(a), (0.17f + 0.0125f) * Mathf.Sin(a), aspect);
                Vector2 i = FromCentre((0.17f - 0.0125f) * Mathf.Cos(a), (0.17f - 0.0125f) * Mathf.Sin(a), aspect);
                outer[k] = b.Vertex(o.x, o.y, Paint, Pale);
                inner[k] = b.Vertex(i.x, i.y, Paint, Pale);
            }
            b.Band(outer, inner);
            for (int ray = 0; ray < Rays; ray++)
            {
                float turn = ray * 2 * Mathf.PI / Rays;
                float c = Mathf.Cos(turn), s = Mathf.Sin(turn);
                // (the canvas' rotate: (x, y) -> (x c - y s, x s + y c))
                Vector2 Rot(float x, float y) => FromCentre(x * c - y * s, x * s + y * c, aspect);
                Vector2 p0 = Rot(-0.025f, -0.19f), p1 = Rot(0.025f, -0.19f), p2 = Rot(0, -0.36f);
                b.Face(b.Vertex(p0.x, p0.y, Paint, Pale), b.Vertex(p1.x, p1.y, Paint, Pale), b.Vertex(p2.x, p2.y, Paint, Pale));
            }
            // the baked boss and rim, as they are
            int face = FaceVertices(baked);
            int first = b.P.Count;
            for (int v = face; v < baked.Vertices; v++)
            {
                b.P.Add(new Vector3(baked.Positions[v * 3], baked.Positions[v * 3 + 1], baked.Positions[v * 3 + 2]));
                b.N.Add(new Vector3(baked.Normals[v * 3], baked.Normals[v * 3 + 1], baked.Normals[v * 3 + 2]));
                b.C.Add(new Color32(baked.Rgba[v * 4], baked.Rgba[v * 4 + 1], baked.Rgba[v * 4 + 2], baked.Rgba[v * 4 + 3]));
                b.Smooth.Add(baked.Smooth[v]);
                b.Metal.Add(baked.Metal[v]);
            }
            for (int t = 0; t < baked.Indices.Length; t += 3)
            {
                int a = baked.Indices[t], bb = baked.Indices[t + 1], cc = baked.Indices[t + 2];
                if (a < face || bb < face || cc < face) continue;
                b.I.Add(a - face + first); b.I.Add(bb - face + first); b.I.Add(cc - face + first);
            }
            return ToEntry(baked, b);
        }

        /// <summary>A painted band round the oval from <paramref name="from"/> to <paramref name="to"/> in from its edge (in widths across, the height's way scaled alike).</summary>
        private static void OvalBand(Builder b, float from, float to, Color32 colour, int segments, float aspect)
        {
            var outer = new int[segments];
            var inner = new int[segments];
            for (int k = 0; k < segments; k++)
            {
                float a = k * 2 * Mathf.PI / segments;
                // the canvas insets the ellipse by `inset` px across and inset * h / w down: the same fraction of each axis
                Vector2 o = OnOval(a, from, aspect), i = OnOval(a, to, aspect);
                outer[k] = b.Vertex(o.x, o.y, Paint, colour);
                inner[k] = b.Vertex(i.x, i.y, Paint, colour);
            }
            b.Band(outer, inner);
        }

        private static WeaponMeshFile.Entry ToEntry(WeaponMeshFile.Entry baked, Builder b)
        {
            int count = b.P.Count;
            var e = new WeaponMeshFile.Entry
            {
                Key = baked.Key, Kind = baked.Kind, DefaultTint = baked.DefaultTint, Vertices = count,
                Positions = new float[count * 3], Normals = new float[count * 3], Rgba = new byte[count * 4], Smooth = b.Smooth.ToArray(), Metal = b.Metal.ToArray(), Indices = b.I.ToArray(),
            };
            for (int i = 0; i < count; i++)
            {
                e.Positions[i * 3] = b.P[i].x; e.Positions[i * 3 + 1] = b.P[i].y; e.Positions[i * 3 + 2] = b.P[i].z;
                e.Normals[i * 3] = b.N[i].x; e.Normals[i * 3 + 1] = b.N[i].y; e.Normals[i * 3 + 2] = b.N[i].z;
                Color32 c = b.C[i];
                e.Rgba[i * 4] = c.r; e.Rgba[i * 4 + 1] = c.g; e.Rgba[i * 4 + 2] = c.b; e.Rgba[i * 4 + 3] = c.a;
            }
            return e;
        }
    }
}
