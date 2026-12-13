using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The heater shield as the page paints it (src/arenaview.js heaterShield; GV-UNITS F6): a board curved about an upright axis behind it, its outline
    /// cut from the painting (a flat top, straight sides for the top three tenths, then curving in to the point), white (#ece8dc) with the Temple's red
    /// cross pattée (#a2201e, its arms widening to their ends, the crossing at two fifths of the height), a dark rim (#4a3a2a) round the edge and five
    /// nail heads. The weapon bake (unity/Tools~/weaponbake.mjs) keeps only a painting's first fill, so the baked heater is the whole uncut board in one
    /// colour; here the outline is the mesh's own edge and the paint is geometry laid a hair in front of the face (the viewer's meshes have no textures).
    /// The board's size and curve are read off the baked mesh (its height, its half-width across and its sag), so SHIELDS.heater stays the one source.
    /// Better than the page: the back is the bare board (oak, darker), not the painting seen through. Checked against reference-images
    /// armour/european-armour/crusader-templar-shield-arrows-illustration-03 (white field, a red cross to the edges' reach, a grey rim, nail heads).
    /// The mesh is in the JS axes (z not mirrored) and facing +z, as a baked entry is; <see cref="WeaponMeshes.Make"/> mirrors it.
    /// </summary>
    public static class HeaterShield
    {
        public const string Key = "heater";

        private static readonly Color32 Field = new Color32(0xec, 0xe8, 0xdc, 0), Cross = new Color32(0xa2, 0x20, 0x1e, 0), Rim = new Color32(0x4a, 0x3a, 0x2a, 0),
            Nail = new Color32(0x6a, 0x6a, 0x6e, 0), Board = new Color32(0x6b, 0x52, 0x38, 0);

        private const float Paint = 0.0015f, NailLift = 0.004f;

        /// <summary>The board's size off a baked heater: height, radius of the curve, half its angle.</summary>
        public static void Measure(WeaponMeshFile.Entry e, out float height, out float radius, out float half)
        {
            float minY = float.MaxValue, maxY = float.MinValue, maxX = 0, minZ = 0;
            for (int i = 0; i < e.Vertices; i++)
            {
                minY = Math.Min(minY, e.Positions[i * 3 + 1]);
                maxY = Math.Max(maxY, e.Positions[i * 3 + 1]);
                maxX = Math.Max(maxX, Math.Abs(e.Positions[i * 3]));
                minZ = Math.Min(minZ, e.Positions[i * 3 + 2]);
            }
            height = maxY - minY;
            // the ends of the arc: x = R sin(half), z = R cos(half) - R
            float sag = -minZ;
            radius = sag > 1e-5f ? (maxX * maxX + sag * sag) / (2 * sag) : 100f;
            half = (float)Math.Asin(Math.Min(1.0, maxX / radius));
        }

        private sealed class Builder
        {
            public readonly List<Vector3> P = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Color32> C = new List<Color32>();
            public readonly List<byte> Smooth = new List<byte>(), Metal = new List<byte>();
            public readonly List<int> I = new List<int>();
            public float Width, Height, Radius, Half;

            /// <summary>The point of the painting (X across 0..1 from the left, Y down 0..1 from the top) on the board, lifted <paramref name="lift"/> off it, and its normal.</summary>
            public Vector3 At(float x, float y, float lift, out Vector3 normal)
            {
                float theta = -Half + x * 2 * Half;
                normal = new Vector3((float)Math.Sin(theta), 0, (float)Math.Cos(theta));
                float r = Radius + lift;
                return new Vector3(r * normal.x, Height / 2 - y * Height, r * normal.z - Radius);
            }

            public int Vertex(float x, float y, float lift, Color32 colour, bool back = false, byte smooth = 64, byte metal = 0)
            {
                Vector3 p = At(x, y, lift, out Vector3 n);
                P.Add(p);
                N.Add(back ? -n : n);
                C.Add(colour);
                Smooth.Add(smooth);
                Metal.Add(metal);
                return P.Count - 1;
            }

            /// <summary>A triangle seen from the front (+z): counter-clockwise in JS axes as three draws it.</summary>
            public void Tri(int a, int b, int c, bool back = false)
            {
                if (back) { I.Add(a); I.Add(c); I.Add(b); }
                else { I.Add(a); I.Add(b); I.Add(c); }
            }
        }

        /// <summary>The outline's half-width (of the painting's width) at painted height y (0 top, 1 the point).</summary>
        public static float HalfWidthAt(float y)
        {
            if (y <= 0.3f) return 0.5f;
            // the quadratic from (1, 0.3) by (0.98, 0.78) to (0.5, 1): y(t) solved for t
            float a = 0.3f - 2 * 0.78f + 1f, b = 2 * (0.78f - 0.3f), c = 0.3f - y;
            float t = Math.Abs(a) < 1e-6f ? -c / b : (-b + (float)Math.Sqrt(Math.Max(0, b * b - 4 * a * c))) / (2 * a);
            t = Mathf.Clamp01(t);
            float x = (1 - t) * (1 - t) * 1f + 2 * (1 - t) * t * 0.98f + t * t * 0.5f;
            return x - 0.5f;
        }

        public static WeaponMeshFile.Entry Make(WeaponMeshFile.Entry baked)
        {
            Measure(baked, out float height, out float radius, out float half);
            var b = new Builder { Height = height, Radius = radius, Half = half, Width = 2 * radius * half };
            const int rows = 24, columns = 14;
            float[] ys = new float[rows + 1];
            for (int r = 0; r <= rows; r++) ys[r] = r <= 6 ? 0.3f * r / 6 : 0.3f + 0.7f * (float)Math.Pow((r - 6) / (float)(rows - 6), 0.85);
            // the board, front (the field) and back (bare oak): a grid whose rows span the outline
            foreach (bool back in new[] { false, true })
            {
                var at = new int[rows + 1, columns + 1];
                for (int r = 0; r <= rows; r++)
                {
                    float hw = r == rows ? 0 : HalfWidthAt(ys[r]);
                    for (int k = 0; k <= columns; k++) at[r, k] = b.Vertex(0.5f - hw + 2 * hw * k / columns, ys[r], back ? -0.002f : 0, back ? Board : Field, back, back ? (byte)40 : (byte)64);
                }
                for (int r = 0; r < rows; r++)
                    for (int k = 0; k < columns; k++)
                    {
                        // (seen from the front, x to the right and y up: the row below is r + 1)
                        b.Tri(at[r, k], at[r + 1, k], at[r + 1, k + 1], back);
                        b.Tri(at[r, k], at[r + 1, k + 1], at[r, k + 1], back);
                    }
            }
            // the rim: a band from the outline in, 2.5% of the width (half the painting's stroke)
            var outline = new List<Vector2>();
            for (int k = 0; k <= 8; k++) outline.Add(new Vector2(k / 8f, 0));
            for (int r = 1; r <= rows; r++) outline.Add(new Vector2(0.5f + (r == rows ? 0 : HalfWidthAt(ys[r])), ys[r]));
            for (int r = rows - 1; r >= 1; r--) outline.Add(new Vector2(0.5f - HalfWidthAt(ys[r]), ys[r]));
            float band = 0.025f;
            float aspect = b.Height / b.Width;
            int n = outline.Count;
            var inner = new Vector2[n];
            for (int k = 0; k < n; k++)
            {
                // the inward normal in metres (the painting's y is height/width times x), averaged over the two edges
                Vector2 prev = outline[(k - 1 + n) % n], next = outline[(k + 1) % n];
                var d = new Vector2(next.x - prev.x, (next.y - prev.y) * aspect);
                var inward = new Vector2(-d.y, d.x).normalized; // (clockwise outline in the painting's axes: x right, y down; inward is to the right of the way)
                Vector2 centre = new Vector2(0.5f, 0.45f);
                if (Vector2.Dot(inward, new Vector2(centre.x - outline[k].x, (centre.y - outline[k].y) * aspect)) < 0) inward = -inward;
                inner[k] = outline[k] + new Vector2(inward.x * band, inward.y * band / aspect);
            }
            for (int k = 0; k < n; k++)
            {
                int k2 = (k + 1) % n;
                int a = b.Vertex(outline[k].x, outline[k].y, Paint, Rim), c = b.Vertex(outline[k2].x, outline[k2].y, Paint, Rim);
                int d = b.Vertex(inner[k2].x, inner[k2].y, Paint, Rim), e2 = b.Vertex(inner[k].x, inner[k].y, Paint, Rim);
                // (wound to face +z whichever way the outline runs)
                FaceFront(b, a, c, d);
                FaceFront(b, a, d, e2);
            }
            // the cross pattee: four arms from the crossing (0.5, 0.4), each 0.06 of the width wide there and 0.18 at its end
            float cy = 0.4f;
            Arm(b, 0.5f, cy, 0, -1, 0.34f, aspect);
            Arm(b, 0.5f, cy, 0, 1, 0.5f, aspect);
            Arm(b, 0.5f, cy, 1, 0, 0.4f / aspect, aspect);
            Arm(b, 0.5f, cy, -1, 0, 0.4f / aspect, aspect);
            // nail heads
            foreach (Vector2 nail in new[] { new Vector2(0.12f, 0.06f), new Vector2(0.88f, 0.06f), new Vector2(0.5f, 0.06f), new Vector2(0.1f, 0.3f), new Vector2(0.9f, 0.3f) })
            {
                int centre = b.Vertex(nail.x, nail.y, NailLift, Nail, false, 150, 200);
                const int sides = 8;
                int first = b.P.Count;
                for (int s = 0; s < sides; s++)
                {
                    double angle = s * Math.PI * 2 / sides;
                    b.Vertex(nail.x + 0.018f * (float)Math.Cos(angle), nail.y + 0.018f * (float)Math.Sin(angle) / aspect, Paint, Nail, false, 150, 200);
                }
                for (int s = 0; s < sides; s++) FaceFront(b, centre, first + s, first + (s + 1) % sides);
            }
            return ToEntry(baked, b);
        }

        /// <summary>An arm of the cross from (cx, cy) the painting's way (dx, dy), <paramref name="length"/> of the height, laid on the board in strips.</summary>
        private static void Arm(Builder b, float cx, float cy, float dx, float dy, float length, float aspect)
        {
            const int strips = 10;
            int prevL = -1, prevR = -1;
            for (int s = 0; s <= strips; s++)
            {
                float t = s / (float)strips;
                float halfWidth = 0.03f + (0.09f - 0.03f) * t; // (of the width)
                // along: in the painting's units, y in heights; across: x in widths
                float ax = cx + dx * length * t * aspect, ay = cy + dy * length * t;
                float lx, ly, rx, ry;
                if (dx == 0) { lx = ax - halfWidth; ly = ay; rx = ax + halfWidth; ry = ay; }
                else { lx = ax; ly = ay - halfWidth / aspect; rx = ax; ry = ay + halfWidth / aspect; }
                int l = b.Vertex(lx, ly, Paint, Cross), r = b.Vertex(rx, ry, Paint, Cross);
                if (s > 0) { FaceFront(b, prevL, prevR, r); FaceFront(b, prevL, r, l); }
                prevL = l;
                prevR = r;
            }
        }

        /// <summary>A painted triangle wound to face +z (the board's front).</summary>
        private static void FaceFront(Builder b, int a, int c, int d)
        {
            Vector3 n = Vector3.Cross(b.P[c] - b.P[a], b.P[d] - b.P[a]);
            if (n.z >= 0) b.Tri(a, c, d);
            else b.Tri(a, d, c);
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
                e.Rgba[i * 4] = c.r; e.Rgba[i * 4 + 1] = c.g; e.Rgba[i * 4 + 2] = c.b; e.Rgba[i * 4 + 3] = 0;
            }
            return e;
        }
    }
}
