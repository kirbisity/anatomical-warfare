using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The standards' cloths as the page paints them (weaponview.js buildStandard: each cloth a canvas texture), drawn the Unity way (owner rule D61, as
    /// <see cref="ShieldFaces"/> draws the scutum's motif). The bake keeps a canvas' first fill only (unity/Tools~/weaponbake.mjs, "Not carried"), so every
    /// standard came out a plain sheet of its side's colour: the knight's banner without its pale cross, the sancak without its crescent, the nobori without
    /// its crest, the command flag without its flame border and disc, the vexillum without its fringe and its legion. Here each cloth's painting is laid on it
    /// as geometry a hair proud of it (<see cref="ShellDecal"/>), on both its faces, in the page's colours (not the side's tint).
    /// In the JS axes, as a baked entry is: the cloth stands in the staff's plane (x = 0), its canvas' left edge on the staff's side.
    /// </summary>
    public static class StandardCloths
    {
        /// <summary>The weapon kinds whose cloth is painted here (weapons.js: the standards with a cloth; the tug and the pamitl have none).</summary>
        public static readonly string[] Kinds = { "banner", "lingQi", "sancak", "nobori", "vexillum" };

        public static readonly Color32 Cream = new Color32(0xf2, 0xee, 0xe4, 0), Gold = new Color32(0xd6, 0xa7, 0x43, 0), Flame = new Color32(0xe8, 0xc2, 0x3a, 0);
        private const float Lift = 0.002f;
        private const byte Rough = 90;

        /// <summary>The entry with its cloth painted (<paramref name="flag"/>: with an army's own flag, ArmyFlags), or the entry itself (not a standard, or no cloth found).</summary>
        public static WeaponMeshFile.Entry Paint(WeaponMeshFile.Entry e, string flag = null)
        {
            if (e.Kind != 0 || e.Vertices == 0 || Array.IndexOf(Kinds, e.Key) < 0) return e;
            // the cloth: the points tinted with the side's colour; its rectangle (the canvas' box) in z (across) and y (up)
            float z0 = float.MaxValue, z1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            int cloth = 0;
            for (int v = 0; v < e.Vertices; v++)
            {
                if (!Tinted(e, v)) continue;
                cloth++;
                z0 = Math.Min(z0, e.Positions[v * 3 + 2]); z1 = Math.Max(z1, e.Positions[v * 3 + 2]);
                y0 = Math.Min(y0, e.Positions[v * 3 + 1]); y1 = Math.Max(y1, e.Positions[v * 3 + 1]);
            }
            if (cloth < 3 || z1 - z0 < 0.05f || y1 - y0 < 0.05f) return e;
            var canvas = new Canvas(z0, z1, y0, y1);
            var shell = new ShellDecal(e.Positions, e.Indices, v => Tinted(e, v));
            var mesh = new ShellDecal.Mesh();
            foreach (float side in new[] { 1f, -1f })
            {
                float s = side;
                ShellDecal.Projection at = (float a, float b, out Vector3 p, out Vector3 n) => shell.Cast(new Vector3(s, b, a), new Vector3(-s, 0, 0), out p, out n);
                // (the writing the right way round on either face: seen from its +x side, the staff's side of the cloth is on the reader's right as men are drawn)
                foreach (Shape shape in ShapesOf(flag == null ? e.Key : flag.StartsWith("plain") ? "plain" : ArmyFlagCloths.Paints(flag) ? flag : e.Key, canvas, side > 0 == Hacs.Sim.SimSpace.True)) ShellDecal.Fill(mesh, at, shape.Points, Lift + shape.Layer * 0.0012f, shape.Colour, Rough, 0);
            }
            return mesh.Count == 0 ? e : ShieldFaces.Join(e, mesh);
        }

        private static bool Tinted(WeaponMeshFile.Entry e, int v) => e.Rgba[v * 4 + 3] == 255;

        /// <summary>The cloth of a standard's entry: its rectangle (the canvas' box) and where its plane stands (x); false for an entry without one.</summary>
        public static bool ClothOf(WeaponMeshFile.Entry e, out Canvas canvas, out float x)
        {
            canvas = default; x = 0;
            if (e.Kind != 0 || e.Vertices == 0 || Array.IndexOf(Kinds, e.Key) < 0) return false;
            float z0 = float.MaxValue, z1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            int cloth = 0;
            for (int v = 0; v < e.Vertices; v++)
            {
                if (!Tinted(e, v)) continue;
                cloth++;
                x += e.Positions[v * 3];
                z0 = Math.Min(z0, e.Positions[v * 3 + 2]); z1 = Math.Max(z1, e.Positions[v * 3 + 2]);
                y0 = Math.Min(y0, e.Positions[v * 3 + 1]); y1 = Math.Max(y1, e.Positions[v * 3 + 1]);
            }
            if (cloth < 3 || z1 - z0 < 0.05f || y1 - y0 < 0.05f) return false;
            x /= cloth;
            canvas = new Canvas(z0, z1, y0, y1);
            return true;
        }

        /// <summary>The entry without its cloth: staff, point and bar (the cloth is drawn as cloth: <see cref="FlagCloths"/>).</summary>
        public static WeaponMeshFile.Entry Bare(WeaponMeshFile.Entry e)
        {
            var kept = new List<int>(e.Indices.Length);
            for (int t = 0; t + 2 < e.Indices.Length; t += 3)
            {
                if (Tinted(e, e.Indices[t]) && Tinted(e, e.Indices[t + 1]) && Tinted(e, e.Indices[t + 2])) continue;
                kept.Add(e.Indices[t]); kept.Add(e.Indices[t + 1]); kept.Add(e.Indices[t + 2]);
            }
            return new WeaponMeshFile.Entry
            {
                Key = e.Key, Kind = e.Kind, DefaultTint = e.DefaultTint, Vertices = e.Vertices, Positions = e.Positions, Normals = e.Normals, Rgba = e.Rgba, Smooth = e.Smooth, Metal = e.Metal,
                Indices = kept.ToArray(),
            };
        }

        /// <summary>
        /// What is drawn of the entry's cloth, as pieces that bend with it (<see cref="FlagSurface"/>, cut along a grid of <paramref name="across"/> by
        /// <paramref name="down"/> lines): its own ground as the bake has it (any outline) on both faces, and the painting <see cref="Paint"/> lays on it, a hair
        /// proud. <paramref name="face"/>: +1 where the cloth's own normal (FlagCloth.Normal) looks the mesh's +x way, -1 where the other. Null for an entry without a cloth.
        /// </summary>
        public static FlagSurface Soft(WeaponMeshFile.Entry e, string flag, float face, int across, int down)
        {
            if (!ClothOf(e, out Canvas c, out _)) return null;
            var surface = new FlagSurface(across, down);
            var ring = new List<float>(64);
            const float Half = 0.0005f;
            // the ground: every triangle of the cloth that lies in its plane (not its rim), on the face it looks from; a bake with one face only gets the other too
            bool front = false, back = false;
            for (int pass = 0; pass < 2; pass++)
                for (int t = 0; t + 2 < e.Indices.Length; t += 3)
                {
                    int a = e.Indices[t], b = e.Indices[t + 1], d = e.Indices[t + 2];
                    if (!Tinted(e, a) || !Tinted(e, b) || !Tinted(e, d)) continue;
                    float nx = e.Normals[a * 3] + e.Normals[b * 3] + e.Normals[d * 3];
                    if (Math.Abs(nx) < 1.5f) continue;
                    if (pass == 0) { if (nx > 0) front = true; else back = true; continue; }
                    ring.Clear();
                    foreach (int v in new[] { a, b, d }) { ring.Add((c.Z1 - e.Positions[v * 3 + 2]) / c.W); ring.Add((c.Y1 - e.Positions[v * 3 + 1]) / c.H); }
                    uint colour = e.Rgba[a * 4] | (uint)e.Rgba[a * 4 + 1] << 8 | (uint)e.Rgba[a * 4 + 2] << 16 | 255u << 24;
                    float side = nx > 0 ? 1 : -1;
                    surface.Add(ring, colour, side * face * Half);
                    if (!(front && back)) surface.Add(ring, colour, -side * face * Half);
                }
            foreach (float side in new[] { 1f, -1f })
                foreach (Shape shape in ShapesOf(flag == null ? e.Key : flag.StartsWith("plain") ? "plain" : ArmyFlagCloths.Paints(flag) ? flag : e.Key, c, side > 0 == Hacs.Sim.SimSpace.True))
                {
                    ring.Clear();
                    for (int p = 0; p < shape.Points.Count; p++) { ring.Add((c.Z1 - shape.Points[p].x) / c.W); ring.Add((c.Y1 - shape.Points[p].y) / c.H); }
                    Color32 paint = shape.Colour;
                    surface.Add(ring, paint.r | (uint)paint.g << 8 | (uint)paint.b << 16, side * face * (Half + Lift + shape.Layer * 0.0012f));
                }
            surface.Seal();
            return surface;
        }

        /// <summary>A convex piece of the painting, in the cloth's (z, y).</summary>
        public readonly struct Shape
        {
            public Shape(List<Vector2> points, Color32 colour, int layer = 0) { Points = points; Colour = colour; Layer = layer; }
            public List<Vector2> Points { get; }
            public Color32 Colour { get; }
            /// <summary>How many pieces deep it lies: one laid over another a hair prouder.</summary>
            public int Layer { get; }
        }

        /// <summary>The canvas over the cloth: (fx, fy) as the page's canvas has them (0..1, x from the staff's side, y down) to the cloth's (z, y).</summary>
        public readonly struct Canvas
        {
            public Canvas(float z0, float z1, float y0, float y1) { Z0 = z0; Z1 = z1; Y0 = y0; Y1 = y1; }
            public float Z0 { get; }
            public float Z1 { get; }
            public float Y0 { get; }
            public float Y1 { get; }
            public float W => Z1 - Z0;
            public float H => Y1 - Y0;
            public Vector2 At(float fx, float fy) => new Vector2(Z1 - fx * W, Y1 - fy * H);
        }

        /// <summary>What the page paints on the kind's cloth (weaponview.js buildStandard, case by case), as convex pieces.</summary>
        public static List<Shape> ShapesOf(string key, Canvas c, bool turned = false)
        {
            var shapes = new List<Shape>();
            void Rect(float fx0, float fy0, float fx1, float fy1, Color32 colour) =>
                shapes.Add(new Shape(new List<Vector2> { c.At(fx0, fy0), c.At(fx1, fy0), c.At(fx1, fy1), c.At(fx0, fy1) }, colour));
            // a disc: its centre in the canvas' fractions, its radius in metres
            void Disc(float fx, float fy, float r, Color32 colour, int sides = 24)
            {
                Vector2 m = c.At(fx, fy);
                var ring = new List<Vector2>();
                for (int k = 0; k < sides; k++) { double th = 2 * Math.PI * k / sides; ring.Add(m + new Vector2((float)Math.Cos(th), (float)Math.Sin(th)) * r); }
                shapes.Add(new Shape(ring, colour));
            }
            if (ArmyFlagCloths.Paints(key)) return ArmyFlagCloths.ShapesOf(key, c, turned);
            switch (key)
            {
                case "banner":
                    // 'knights': the field and a pale cross (the canvas' bars 0.42 to 0.58 each way)
                    Rect(0.42f, 0.005f, 0.58f, 0.42f, Cream);
                    Rect(0.42f, 0.58f, 0.58f, 0.995f, Cream);
                    Rect(0.005f, 0.42f, 0.995f, 0.58f, Cream);
                    break;
                case "nobori":
                    // the nobori: a white crest near its head (a disc 0.3 of the width across, at 0.14 of the height)
                    Disc(0.5f, 0.14f, 0.3f * c.W, Cream);
                    break;
                case "sancak":
                    // 'ottomans': a white disc with the field's disc laid over it, off to the fly: a crescent
                    Crescent(shapes, c.At(0.32f, 0.5f), 0.24f * c.H, c.At(0.37f, 0.5f), 0.2f * c.H, Cream);
                    break;
                case "lingQi":
                {
                    // 'chinese': seven yellow flame tongues along the foot and a yellow disc; the cloth is cut to a right triangle, its foot running from the
                    // staff's corner (canvas y 1) up to the point (canvas y 0.85), so a tongue stands on that edge, as much of it as the cut leaves
                    float Foot(float fx) => 1f - 0.15f * fx - 0.008f;
                    for (int t = 0; t < 7; t++)
                    {
                        float x0 = t / 7f, xm = x0 + 1f / 14f, x1 = x0 + 1f / 7f;
                        float tip = Math.Min(0.86f, Foot(xm) - 0.01f);
                        if (Foot(xm) - tip < 0.02f) continue;
                        shapes.Add(new Shape(new List<Vector2> { c.At(x0 + 0.004f, Foot(x0 + 0.004f)), c.At(xm, tip), c.At(x1 - 0.004f, Foot(x1 - 0.004f)) }, Flame));
                    }
                    Disc(0.28f, 0.55f, 0.16f * c.H, Flame);
                    break;
                }
                case "vexillum":
                {
                    // 'romans': a gold fringe along the foot, nine tassels hanging into it, and the legion in gold letters: LEG over XVIII
                    Rect(0.005f, 0.9f, 0.995f, 0.995f, Gold);
                    for (int t = 0; t < 9; t++) { float x = (t + 0.3f) * (1f / 9f); Rect(x, 0.86f, x + 1f / 30f, 0.9f, Gold); }
                    Letters(shapes, c, "LEG", 0.36f, Gold, turned);
                    Letters(shapes, c, "XVIII", 0.62f, Gold, turned);
                    break;
                }
            }
            return shapes;
        }

        /// <summary>The outer disc less the inner one, cut in horizontal slabs into convex quads (the part of each slab left of the inner disc, and right of it).</summary>
        private static void Crescent(List<Shape> shapes, Vector2 outer, float R, Vector2 inner, float r, Color32 colour, int slabs = 24)
        {
            // (in the cloth's axes: x here is z, across; the canvas' "right" (the fly) is towards smaller z, so "left of the inner disc" is the larger z)
            var left = new List<(float Y, float A, float B)>();
            var right = new List<(float Y, float A, float B)>();
            for (int k = 0; k <= slabs; k++)
            {
                float y = -R + 2 * R * k / slabs;
                float yy = Math.Min(R, Math.Abs(y)), half = (float)Math.Sqrt(Math.Max(0, R * R - yy * yy));
                float oHi = outer.x + half, oLo = outer.x - half;
                float dy = outer.y + y - inner.y;
                if (Math.Abs(dy) >= r) { left.Add((y, oHi, oLo)); right.Add((y, oLo, oLo)); continue; }
                float ih = (float)Math.Sqrt(r * r - dy * dy), iHi = inner.x + ih, iLo = inner.x - ih;
                left.Add((y, oHi, Math.Max(oLo, Math.Min(oHi, iHi))));
                right.Add((y, Math.Min(oHi, Math.Max(oLo, iLo)), oLo));
            }
            foreach (var band in new[] { left, right })
                for (int k = 0; k < slabs; k++)
                {
                    var (ya, a0, a1) = band[k];
                    var (yb, b0, b1) = band[k + 1];
                    if (a0 - a1 < 1e-4f && b0 - b1 < 1e-4f) continue;
                    shapes.Add(new Shape(new List<Vector2>
                    {
                        new Vector2(a0, outer.y + ya), new Vector2(b0, outer.y + yb), new Vector2(b1, outer.y + yb), new Vector2(a1, outer.y + ya),
                    }, colour));
                }
        }

        // The capitals the legion's name needs, as strokes on a box one high (x across, y up): a bold serif's caps, drawn as straight bars.
        private static readonly Dictionary<char, (float Width, float[][] Strokes)> Glyphs = new Dictionary<char, (float, float[][])>
        {
            ['L'] = (0.55f, new[] { new[] { 0f, 1f, 0f, 0f }, new[] { 0f, 0f, 0.55f, 0f } }),
            ['E'] = (0.55f, new[] { new[] { 0f, 1f, 0f, 0f }, new[] { 0f, 1f, 0.55f, 1f }, new[] { 0f, 0.5f, 0.45f, 0.5f }, new[] { 0f, 0f, 0.55f, 0f } }),
            ['G'] = (0.7f, new[] { new[] { 0.65f, 0.9f, 0.45f, 1f }, new[] { 0.45f, 1f, 0.2f, 1f }, new[] { 0.2f, 1f, 0f, 0.75f }, new[] { 0f, 0.75f, 0f, 0.25f }, new[] { 0f, 0.25f, 0.2f, 0f },
                new[] { 0.2f, 0f, 0.5f, 0f }, new[] { 0.5f, 0f, 0.7f, 0.2f }, new[] { 0.7f, 0.2f, 0.7f, 0.45f }, new[] { 0.7f, 0.45f, 0.4f, 0.45f } }),
            ['X'] = (0.65f, new[] { new[] { 0f, 1f, 0.65f, 0f }, new[] { 0f, 0f, 0.65f, 1f } }),
            ['V'] = (0.65f, new[] { new[] { 0f, 1f, 0.325f, 0f }, new[] { 0.325f, 0f, 0.65f, 1f } }),
            ['I'] = (0.12f, new[] { new[] { 0.06f, 1f, 0.06f, 0f } }),
        };

        /// <summary>A line of capitals centred across the cloth at canvas height <paramref name="fy"/>: the page's bold serif at 0.2 of the cloth's height (caps about 0.14).</summary>
        private static void Letters(List<Shape> shapes, Canvas c, string text, float fy, Color32 colour, bool turned)
        {
            float cap = 0.14f * c.H, bar = 0.2f * cap, gap = 0.22f;
            float width = 0;
            foreach (char ch in text) width += Glyphs[ch].Width + gap;
            width -= gap;
            // (the canvas' x runs from the staff (larger z) out to the fly: a letter's x along -z, read from the face the canvas is painted on)
            Vector2 mid = c.At(0.5f, fy);
            // (on the other face, from the fly in to the staff)
            float x = -width / 2, way = turned ? 1f : -1f;
            foreach (char ch in text)
            {
                var (w, strokes) = Glyphs[ch];
                foreach (float[] s in strokes)
                {
                    Vector2 a = mid + new Vector2(way * (x + s[0]) * cap, (s[1] - 0.5f) * cap), b = mid + new Vector2(way * (x + s[2]) * cap, (s[3] - 0.5f) * cap);
                    Vector2 along = b - a;
                    if (along.sqrMagnitude < 1e-10f) continue;
                    along.Normalize();
                    // (each bar stretched by half its width at both ends, so the bars of a glyph meet)
                    a -= along * (bar / 2); b += along * (bar / 2);
                    Vector2 side = new Vector2(-along.y, along.x) * (bar / 2);
                    shapes.Add(new Shape(new List<Vector2> { a + side, b + side, b - side, a - side }, colour));
                }
                x += w + gap;
            }
        }
    }
}
