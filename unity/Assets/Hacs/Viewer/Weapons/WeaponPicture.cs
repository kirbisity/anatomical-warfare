using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A weapon's or a shield's picture for the rosters, drawn from its own mesh (the one a fight draws: <see cref="WeaponMeshes.Drawn"/>) by a small rasteriser of this class's own: no
    /// scene, no shader and no graphics card, so the editor's bake and a check outside Unity draw the same picture to the pixel. A weapon lies aslant, its point to the upper right; one
    /// too long to be seen whole shows its head near, the haft running off the picture; a shield stands facing.
    /// </summary>
    public static class WeaponPicture
    {
        /// <summary>One picture's size, and how many stand in a row of the sheet.</summary>
        public const int Width = 240, Height = 304, Columns = 12;
        private const int Fine = 3;                      // (drawn so many times larger, then averaged: smooth edges)
        private const float Margin = 14f, Tilt = 36f;    // px; degrees off upright
        // The most of a weapon shown (m), and the least the picture spans (a knife is not blown up to a sword's size).
        private const float Longest = 1.45f, Shortest = 0.42f;
        // The portraits' own ground (portraits.mjs), so a row of cards is one set.
        private static readonly Vector3 Ground = new Vector3(0.102f, 0.122f, 0.173f);
        // Cloth and paint a side's colour would tint, in no side's colour.
        private static readonly Color32 Plain = new Color32(196, 178, 148, 255);

        /// <summary>The sheet of the kinds in order ("longsword", "shield/heater"), row by row from the top left; rows of pixels from the top. A kind with no mesh leaves its ground.</summary>
        public static Color32[] Sheet(WeaponMeshFile file, IReadOnlyList<string> ids, out int width, out int height, out List<string> missing)
        {
            int rows = (ids.Count + Columns - 1) / Columns;
            width = Width * Columns;
            height = Height * rows;
            missing = new List<string>();
            var sheet = new Color32[width * height];
            for (int n = 0; n < ids.Count; n++)
            {
                Color32[] one = Draw(file, ids[n]);
                if (one == null) { missing.Add(ids[n]); one = Blank(); }
                int x0 = n % Columns * Width, y0 = n / Columns * Height;
                for (int y = 0; y < Height; y++) Array.Copy(one, y * Width, sheet, (y0 + y) * width + x0, Width);
            }
            return sheet;
        }

        private static Color32[] Blank()
        {
            var one = new Color32[Width * Height];
            for (int i = 0; i < one.Length; i++) one[i] = Out(Ground);
            return one;
        }

        /// <summary>One kind's picture, rows from the top; null where it has no mesh.</summary>
        public static Color32[] Draw(WeaponMeshFile file, string id)
        {
            bool shield = id.StartsWith("shield/", StringComparison.Ordinal);
            int at = file.IndexOf(shield ? id.Substring(7) : id, shield ? 1 : 0);
            if (at < 0 || file.Entries[at].Vertices == 0) return null;
            WeaponMeshFile.Entry whole = file.Entries[at];
            // (a shield's face that a fight draws in a shader of its own, the rattan and the riot board, is in the whole mesh)
            WeaponMeshFile.Entry e = shield && (whole.Key == ShieldFaces.Tengpai || whole.Key == RiotShield.Key) ? whole : WeaponMeshes.Drawn(whole);
            Color32 tint = whole.DefaultTint != 0 ? new Color32((byte)(whole.DefaultTint >> 16), (byte)(whole.DefaultTint >> 8), (byte)whole.DefaultTint, 255) : Plain;

            var points = new Vector3[e.Vertices];
            var normals = new Vector3[e.Vertices];
            for (int i = 0; i < e.Vertices; i++)
            {
                points[i] = new Vector3(e.Positions[i * 3], e.Positions[i * 3 + 1], e.Positions[i * 3 + 2]);
                normals[i] = new Vector3(e.Normals[i * 3], e.Normals[i * 3 + 1], e.Normals[i * 3 + 2]);
            }
            // seen from its broadest side, turned a little so that it has a depth
            float turn = shield ? 0f : Broadest(points, e.Indices);
            Turn(points, normals, (turn + (shield ? 22f : 14f)) * Mathf.PI / 180f);
            // (a bow is its curve: seen whole, however long)
            bool entire = shield || id.EndsWith("ow", StringComparison.Ordinal) && id != "crossbow" || id == "yumi";
            Frame(points, shield, entire, out Vector2 axis, out Vector2 middle, out float scale);

            int w = Width * Fine, h = Height * Fine;
            var depth = new float[w * h];
            var light = new Vector3[w * h];
            for (int i = 0; i < depth.Length; i++) { depth[i] = float.NegativeInfinity; light[i] = Ground; }
            // the picture's plane: x to the right, y up, z to the eye
            var screen = new Vector3[e.Vertices];
            var side = new Vector2(axis.y, -axis.x);
            for (int i = 0; i < e.Vertices; i++)
            {
                Vector2 flat = side * (points[i].x - middle.x) + axis * (points[i].y - middle.y);
                screen[i] = new Vector3(w * 0.5f + flat.x * scale * Fine, h * 0.5f - flat.y * scale * Fine, points[i].z);
                Vector2 lie = side * normals[i].x + axis * normals[i].y;
                normals[i] = new Vector3(lie.x, lie.y, normals[i].z);
            }
            for (int t = 0; t + 2 < e.Indices.Length; t += 3) Fill(e, tint, screen, normals, e.Indices[t], e.Indices[t + 1], e.Indices[t + 2], depth, light, w, h);

            var picture = new Color32[Width * Height];
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    Vector3 sum = Vector3.zero;
                    for (int j = 0; j < Fine; j++) for (int i = 0; i < Fine; i++) sum += light[(y * Fine + j) * w + x * Fine + i];
                    picture[y * Width + x] = Out(sum / (Fine * Fine));
                }
            return picture;
        }

        // The turn about its length (degrees) from which most of it is seen: a blade's flat, an axe's side, a bow's curve.
        private static float Broadest(Vector3[] points, int[] indices)
        {
            float best = -1f, turn = 0f;
            for (int degrees = 0; degrees < 180; degrees += 10)
            {
                float a = degrees * Mathf.PI / 180f, seen = 0f;
                // (the eye on +z after a turn by a about y)
                var eye = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                for (int t = 0; t + 2 < indices.Length; t += 3)
                    seen += Mathf.Abs(Vector3.Dot(Vector3.Cross(points[indices[t + 1]] - points[indices[t]], points[indices[t + 2]] - points[indices[t]]), eye));
                if (seen > best * 1.001f) { best = seen; turn = degrees; }
            }
            return turn;
        }

        private static void Turn(Vector3[] points, Vector3[] normals, float a)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            Vector3 One(Vector3 v) => new Vector3(c * v.x + s * v.z, v.y, -s * v.x + c * v.z);
            for (int i = 0; i < points.Length; i++) { points[i] = One(points[i]); normals[i] = One(normals[i]); }
        }

        // How it lies in the picture: which way its length runs, the point of it at the middle, and its scale (px a metre).
        private static void Frame(Vector3[] points, bool shield, bool all, out Vector2 axis, out Vector2 middle, out float scale)
        {
            float a = shield ? 0f : Tilt * Mathf.PI / 180f;
            axis = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            float top = float.MinValue, foot = float.MaxValue;
            foreach (Vector3 p in points) { top = Mathf.Max(top, p.y); foot = Mathf.Min(foot, p.y); }
            // (the most of it that is shown, from its point down)
            if (!all) foot = Mathf.Max(foot, top - Longest);
            var side = new Vector2(axis.y, -axis.x);
            Vector2 low = new Vector2(float.MaxValue, float.MaxValue), high = -low;
            foreach (Vector3 p in points)
            {
                if (p.y < foot - 1e-4f) continue;
                Vector2 flat = side * p.x + axis * p.y;
                low = Vector2.Min(low, flat);
                high = Vector2.Max(high, flat);
            }
            Vector2 span = Vector2.Max(high - low, new Vector2(1e-3f, 1e-3f));
            scale = Mathf.Min((Width - 2 * Margin) / span.x, (Height - 2 * Margin) / span.y);
            scale = Mathf.Min(scale, (Height - 2 * Margin) / (Shortest * axis.y));
            Vector2 mid = (low + high) * 0.5f;
            // (back from the picture's plane to the weapon's own)
            middle = new Vector2(Vector2.Dot(mid, side), Vector2.Dot(mid, axis));
        }

        private static void Fill(WeaponMeshFile.Entry e, Color32 tint, Vector3[] at, Vector3[] normals, int a, int b, int c, float[] depth, Vector3[] light, int w, int h)
        {
            Vector3 A = at[a], B = at[b], C = at[c];
            float area = (B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x);
            if (Mathf.Abs(area) < 1e-6f) return;
            int x0 = Mathf.Max(0, (int)Mathf.Min(A.x, Mathf.Min(B.x, C.x))), x1 = Mathf.Min(w - 1, (int)Mathf.Max(A.x, Mathf.Max(B.x, C.x)) + 1);
            int y0 = Mathf.Max(0, (int)Mathf.Min(A.y, Mathf.Min(B.y, C.y))), y1 = Mathf.Min(h - 1, (int)Mathf.Max(A.y, Mathf.Max(B.y, C.y)) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float u = ((B.x - px) * (C.y - py) - (B.y - py) * (C.x - px)) / area, v = ((C.x - px) * (A.y - py) - (C.y - py) * (A.x - px)) / area, o = 1f - u - v;
                    if (u < 0f || v < 0f || o < 0f) continue;
                    float z = u * A.z + v * B.z + o * C.z;
                    int i = y * w + x;
                    if (z <= depth[i]) continue;
                    depth[i] = z;
                    Vector3 n = (normals[a] * u + normals[b] * v + normals[c] * o).normalized;
                    if (n.z < 0f) n = -n;
                    Vector3 colour = Albedo(e, tint, a) * u + Albedo(e, tint, b) * v + Albedo(e, tint, c) * o;
                    float smooth = (e.Smooth[a] * u + e.Smooth[b] * v + e.Smooth[c] * o) / 255f, metal = (e.Metal[a] * u + e.Metal[b] * v + e.Metal[c] * o) / 255f;
                    light[i] = Screen(Shade(colour, n, smooth, metal));
                }
        }

        private static Vector3 Albedo(WeaponMeshFile.Entry e, Color32 tint, int i)
        {
            Color32 c = WeaponMeshes.Wood(e, new Color32(e.Rgba[i * 4], e.Rgba[i * 4 + 1], e.Rgba[i * 4 + 2], e.Rgba[i * 4 + 3]));
            Vector3 colour = Linear(c);
            return c.a == 255 ? Vector3.Scale(colour, Linear(tint)) : colour;
        }

        private static Vector3 Linear(Color32 c) => new Vector3(Mathf.Pow(c.r / 255f, 2.2f), Mathf.Pow(c.g / 255f, 2.2f), Mathf.Pow(c.b / 255f, 2.2f));

        private static readonly Vector3 Key = new Vector3(-0.5f, 0.62f, 0.6f).normalized, Rim = new Vector3(0.75f, 0.1f, 0.25f).normalized;

        // A table in a studio: a key light from the upper left, a weaker one from the right, light all round; metal mirrors a bright ceiling, a long lamp and a dark floor.
        private static Vector3 Shade(Vector3 albedo, Vector3 n, float smooth, float metal)
        {
            float key = Mathf.Max(0f, Vector3.Dot(n, Key)), rim = Mathf.Max(0f, Vector3.Dot(n, Rim));
            Vector3 matt = albedo * (0.34f + 0.12f * n.y + 1.25f * key + 0.3f * rim);
            Vector3 back = new Vector3(2f * n.z * n.x, 2f * n.z * n.y, 2f * n.z * n.z - 1f);
            float sharp = Mathf.Lerp(3f, 60f, smooth * smooth);
            float room = Mathf.Lerp(0.18f, 0.95f, Mathf.Clamp01(back.y * 0.5f + 0.5f)) + 0.9f * Mathf.Exp(-Mathf.Pow((back.x + 0.45f) * Mathf.Lerp(1.5f, 4.5f, smooth), 2f));
            float glint = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(back, Key)), sharp) * Mathf.Lerp(0.05f, 1.4f, smooth);
            // (a metal's own colour is what it mirrors in; steel's in the mesh is dark for a fight's sun)
            Vector3 mirror = Vector3.Max(albedo, albedo * 0.6f + new Vector3(0.16f, 0.165f, 0.175f));
            Vector3 steel = mirror * (0.86f * room + glint);
            return Vector3.Lerp(matt + Vector3.one * (glint * 0.12f), steel, metal);
        }

        // Light to the screen's values, the brightest rolled off.
        private static Vector3 Screen(Vector3 c)
        {
            float One(float v) { v = Mathf.Max(0f, v); return Mathf.Pow(v / (1f + 0.28f * v), 1f / 2.2f); }
            return new Vector3(One(c.x), One(c.y), One(c.z));
        }

        private static Color32 Out(Vector3 c)
        {
            byte Byte(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
            return new Color32(Byte(c.x), Byte(c.y), Byte(c.z), 255);
        }
    }
}
