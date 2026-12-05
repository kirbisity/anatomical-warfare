using System;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Camps
{
    /// <summary>
    /// The camps' three painted textures, drawn as the page draws them (render.js buildSengoku crestCurtain and bannerArt, props/rural.js ruralCurtainArt and ruralBamboo), with the page's own seeded
    /// random where it uses one: the curtain's grain from ruralRandom(17), the bamboo's strokes from ruralRandom(FNV-1a of "rural:bamboo"). The page paints them on a 2D canvas (anti-aliased shapes); here every
    /// shape is a rectangle or circle blended over the pixels by its coverage, which is the same picture to a pixel's edge. Nothing here is random but by those seeds.
    /// </summary>
    public static class CampsTextures
    {
        /// <summary>A canvas: rows from the top, as the page's 2D context has them, blended in sRGB 0..1; <see cref="ToTexture"/> turns it over for Unity.</summary>
        public sealed class Canvas
        {
            public readonly int Width, Height;
            public readonly float[] Pixels; // r g b a
            public Canvas(int width, int height) { Width = width; Height = height; Pixels = new float[width * height * 4]; }

            public void Fill(float r, float g, float b) { for (int i = 0; i < Width * Height; i++) { Pixels[i * 4] = r; Pixels[i * 4 + 1] = g; Pixels[i * 4 + 2] = b; Pixels[i * 4 + 3] = 1; } }

            private void Blend(int x, int y, float r, float g, float b, float a)
            {
                if (a <= 0) return;
                int k = (y * Width + x) * 4;
                Pixels[k] += (r - Pixels[k]) * a; Pixels[k + 1] += (g - Pixels[k + 1]) * a; Pixels[k + 2] += (b - Pixels[k + 2]) * a;
            }

            /// <summary>fillRect(x, y, w, h) with an rgba (0..1) fill: a pixel takes its share of the rectangle that covers it.</summary>
            public void Rect(double x, double y, double w, double h, float r, float g, float b, float a)
            {
                int x0 = Math.Max(0, (int)Math.Floor(x)), x1 = Math.Min(Width, (int)Math.Ceiling(x + w));
                int y0 = Math.Max(0, (int)Math.Floor(y)), y1 = Math.Min(Height, (int)Math.Ceiling(y + h));
                for (int py = y0; py < y1; py++)
                {
                    double oy = Math.Min(y + h, py + 1) - Math.Max(y, py);
                    for (int px = x0; px < x1; px++)
                    {
                        double ox = Math.Min(x + w, px + 1) - Math.Max(x, px);
                        Blend(px, py, r, g, b, (float)(a * ox * oy));
                    }
                }
            }

            /// <summary>A filled disc (arc 0..2 PI) of radius <paramref name="radius"/>, edge pixels by coverage.</summary>
            public void Disc(double cx, double cy, double radius, float r, float g, float b, float a)
            {
                int x0 = Math.Max(0, (int)Math.Floor(cx - radius - 1)), x1 = Math.Min(Width, (int)Math.Ceiling(cx + radius + 1));
                int y0 = Math.Max(0, (int)Math.Floor(cy - radius - 1)), y1 = Math.Min(Height, (int)Math.Ceiling(cy + radius + 1));
                for (int py = y0; py < y1; py++)
                    for (int px = x0; px < x1; px++)
                    {
                        double d = Math.Sqrt((px + 0.5 - cx) * (px + 0.5 - cx) + (py + 0.5 - cy) * (py + 0.5 - cy));
                        double cover = Math.Max(0, Math.Min(1, radius - d + 0.5));
                        Blend(px, py, r, g, b, (float)(a * cover));
                    }
            }

            /// <summary>A rectangle filled with a vertical linear gradient from (y0, colour0) to (y1, colour1): the canvas's createLinearGradient(0, y0, 0, y1), colour stops interpolated (alpha too).</summary>
            public void GradientRect(double x, double y, double w, double h, double y0, double y1, float[] c0, float[] c1)
            {
                int ya = Math.Max(0, (int)Math.Floor(y)), yb = Math.Min(Height, (int)Math.Ceiling(y + h));
                int xa = Math.Max(0, (int)Math.Floor(x)), xb = Math.Min(Width, (int)Math.Ceiling(x + w));
                for (int py = ya; py < yb; py++)
                {
                    double t = Math.Max(0, Math.Min(1, (py + 0.5 - y0) / (y1 - y0)));
                    float r = (float)(c0[0] + (c1[0] - c0[0]) * t), g = (float)(c0[1] + (c1[1] - c0[1]) * t), b = (float)(c0[2] + (c1[2] - c0[2]) * t), a = (float)(c0[3] + (c1[3] - c0[3]) * t);
                    for (int px = xa; px < xb; px++) Blend(px, py, r, g, b, a);
                }
            }

            /// <summary>The picture as a Unity texture (row 0 the bottom), sRGB, mipmapped, repeating, anisotropic.</summary>
            public Texture2D ToTexture(string name)
            {
                var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, true, false) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, hideFlags = HideFlags.HideAndDontSave };
                var colours = new Color32[Width * Height];
                for (int y = 0; y < Height; y++)
                    for (int x = 0; x < Width; x++)
                    {
                        int k = (y * Width + x) * 4;
                        colours[(Height - 1 - y) * Width + x] = new Color32((byte)Math.Round(Pixels[k] * 255), (byte)Math.Round(Pixels[k + 1] * 255), (byte)Math.Round(Pixels[k + 2] * 255), 255);
                    }
                texture.SetPixels32(colours);
                texture.Apply(true);
                return texture;
            }
        }

        private static float[] Hex(int hex) => new[] { ((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f };

        /// <summary>The curtain's cloth (crestCurtain, redrawn by ruralCurtainArt at 1024 by 256: cream hemp with two dark bands and three crests, the five cloths' seams, grain, the hem's grime). <paramref name="crest"/> 0xRRGGBB.</summary>
        public static Canvas Curtain(int crest)
        {
            const int w = 1024, h = 256;
            var c = new Canvas(w, h);
            float[] cream = Hex(0xefeadc), ink = Hex(crest);
            c.Fill(cream[0], cream[1], cream[2]);
            // render.js crestCurtain, drawn at twice its 512 by 128
            foreach (double y in new[] { h * 0.08, h * 0.88 }) c.Rect(0, y, w, h * 0.06, 30 / 255f, 30 / 255f, 34 / 255f, 0.85f);
            for (double x = w / 6.0; x < w; x += w / 3.0)
            {
                c.Disc(x, h / 2.0, h * 0.24, ink[0], ink[1], ink[2], 1);
                c.Disc(x, h / 2.0, h * 0.12, cream[0], cream[1], cream[2], 1);
            }
            // ruralCurtainArt: the seams between the five cloths, then the grain (ruralRandom(17)), then the hem
            for (int k = 1; k < 5; k++)
            {
                double y = (256.0 * k) / 5;
                c.Rect(0, y - 1, 1024, 2, 60 / 255f, 50 / 255f, 40 / 255f, 0.18f);
                c.Rect(0, y + 1, 1024, 1, 1, 1, 1, 0.12f);
            }
            var random = new CampsLayout.Random(17);
            for (int i = 0; i < 3000; i++)
            {
                bool light = random.Next() > 0.5;
                double x = random.Next() * 1024, y = random.Next() * 256, width = 1 + random.Next() * 6;
                c.Rect(x, y, width, 1, light ? 1f : 0f, light ? 1f : 0f, light ? 1f : 0f, 0.05f);
            }
            c.GradientRect(0, 200, 1024, 56, 200, 256, new[] { 110 / 255f, 90 / 255f, 60 / 255f, 0f }, new[] { 110 / 255f, 90 / 255f, 60 / 255f, 0.35f });
            Wear(c, 1024, 256, 200, 23);
            return c;
        }

        /// <summary>Not the page's: dirt and wear on a cloth's lower edge, so it is not a perfect sheet. Mud splashes and rubbed-pale streaks, from <paramref name="seed"/> (seeded, as everything here).</summary>
        private static void Wear(Canvas c, int w, int h, int from, uint seed)
        {
            var random = new CampsLayout.Random(seed);
            for (int i = 0; i < w / 8; i++)
            {
                double x = random.Next() * w, depth = random.Next() * random.Next(); // most near the hem
                double y = h - 1 - depth * (h - from), size = 1 + random.Next() * (w / 128.0);
                c.Disc(x, y, size, 70 / 255f, 55 / 255f, 38 / 255f, (float)(0.1 + random.Next() * 0.2));
            }
            for (int i = 0; i < w / 40; i++)
            {
                double x = random.Next() * w, len = (h - from) * (0.3 + random.Next() * 0.7);
                c.Rect(x, h - len, 0.6 + random.Next() * 1.4, len, 90 / 255f, 75 / 255f, 55 / 255f, (float)(0.08 + random.Next() * 0.1));
            }
        }

        // ---- the maps of a physically based material (normal, occlusion), made from the same picture's structure and sized as its albedo; linear textures
        private static Texture2D LinearTexture(string name, int w, int h, Func<int, int, Color32> pixel)
        {
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, hideFlags = HideFlags.HideAndDontSave };
            var colours = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) colours[(h - 1 - y) * w + x] = pixel(x, y);
            texture.SetPixels32(colours);
            texture.Apply(true);
            return texture;
        }

        /// <summary>A tangent-space normal map (rgb = xyz * 0.5 + 0.5, alpha 1) of a height field (rows from the top, wrapping), slope scaled by <paramref name="strength"/>.</summary>
        public static Texture2D NormalMap(string name, float[] height, int w, int h, float strength)
        {
            float H(int x, int y) => height[((y + h) % h) * w + (x + w) % w];
            return LinearTexture(name, w, h, (x, y) =>
            {
                float dx = (H(x + 1, y) - H(x - 1, y)) * 0.5f * strength, dy = (H(x, y + 1) - H(x, y - 1)) * 0.5f * strength;
                var n = new Vector3(-dx, dy, 1).normalized;
                return new Color32((byte)Math.Round((n.x * 0.5f + 0.5f) * 255), (byte)Math.Round((n.y * 0.5f + 0.5f) * 255), (byte)Math.Round((n.z * 0.5f + 0.5f) * 255), 255);
            });
        }

        /// <summary>An occlusion map (URP Lit reads green): 1 open, 0 shut.</summary>
        public static Texture2D OcclusionMap(string name, float[] occlusion, int w, int h)
        {
            return LinearTexture(name, w, h, (x, y) => { byte v = (byte)Math.Round(Math.Max(0, Math.Min(1, occlusion[y * w + x])) * 255); return new Color32(v, v, v, 255); });
        }

        /// <summary>Hemp cloth's relief: a plain weave (threads about 3 texels), seeded fibre noise; <paramref name="seams"/> the horizontal seams' rows (grooves, shut in the occlusion); the hem (the lower <paramref name="hem"/> rows) darker, uneven.</summary>
        public static void Weave(int w, int h, int[] seams, int hem, uint seed, out float[] height, out float[] occlusion)
        {
            var random = new CampsLayout.Random(seed);
            height = new float[w * h];
            occlusion = new float[w * h];
            var fibre = new float[w * h];
            for (int i = 0; i < fibre.Length; i++) fibre[i] = (float)random.Next();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int k = y * w + x;
                    float warp = (float)Math.Sin(2 * Math.PI * x / 3.0), weft = (float)Math.Sin(2 * Math.PI * y / 3.0);
                    height[k] = 0.35f * warp * weft + 0.3f * (fibre[k] - 0.5f);
                    occlusion[k] = 0.9f + 0.1f * (fibre[k] - 0.5f);
                    foreach (int s in seams)
                    {
                        int d = Math.Abs(y - s);
                        if (d <= 1) { height[k] -= d == 0 ? 1.4f : 0.7f; occlusion[k] *= d == 0 ? 0.55f : 0.8f; }
                    }
                    if (y >= h - hem)
                    {
                        float t = (y - (h - hem)) / (float)hem;
                        float dirt = 0.15f + 0.3f * fibre[(k * 7 + 13) % fibre.Length];
                        occlusion[k] *= 1 - t * (0.3f + dirt);
                    }
                }
        }

        /// <summary>Bamboo's relief (a bump from the bamboo's own seeded strokes, which the page makes a normal map of): long grain, the node's ring raised with a groove at either side, the sheath under it; and occlusion shut at the node.</summary>
        public static void BambooRelief(out float[] height, out float[] occlusion)
        {
            const int w = 128, h = 512;
            var random = new CampsLayout.Random(Hash("rural:bamboo-relief"));
            height = new float[w * h];
            occlusion = new float[w * h];
            var grain = new float[w];
            for (int x = 0; x < w; x++) grain[x] = (float)random.Next();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float g = grain[x] * 0.5f + 0.5f * grain[(x + 1) % w], spot = (float)random.Next();
                    float v = 0.4f * g + (spot > 0.985f ? -0.6f : 0f);
                    float ao = 0.95f;
                    double d = Math.Abs(y - h / 2.0);
                    if (d < 4) { v += 1.2f * (float)Math.Cos(d / 4 * Math.PI / 2); ao = 1f; }
                    else if (d < 10) { v -= 0.7f * (float)Math.Cos((d - 4) / 6 * Math.PI / 2); ao = 0.6f + 0.35f * (float)((d - 4) / 6); }
                    height[y * w + x] = v;
                    occlusion[y * w + x] = ao;
                }
        }

        /// <summary>A twisted rope's relief: strands slanting round it (64 by 64 repeating).</summary>
        public static void RopeRelief(out float[] height, out float[] occlusion)
        {
            const int n = 64;
            height = new float[n * n];
            occlusion = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float s = 0.5f + 0.5f * (float)Math.Sin(2 * Math.PI * (x * 4.0 / n + y * 2.0 / n));
                    height[y * n + x] = s;
                    occlusion[y * n + x] = 0.55f + 0.45f * s;
                }
        }

        /// <summary>A nobori's cloth (render.js bannerArt, 64 by 256): the side's colour with a cream crest, a disc over a bar. <paramref name="colour"/> 0xRRGGBB.</summary>
        public static Canvas Banner(int colour)
        {
            const int w = 64, h = 256;
            var c = new Canvas(w, h);
            float[] ground = Hex(colour), cream = Hex(0xefeadc);
            c.Fill(ground[0], ground[1], ground[2]);
            c.Disc(w / 2.0, h * 0.18, w * 0.3, cream[0], cream[1], cream[2], 1);
            c.Rect(w * 0.42, h * 0.32, w * 0.16, h * 0.6, cream[0], cream[1], cream[2], 1);
            Wear(c, w, h, 190, 31);
            return c;
        }

        /// <summary>The page's FNV-1a of a texture's key (props/rural.js ruralHash): the seed of its strokes.</summary>
        public static uint Hash(string text)
        {
            uint seed = 2166136261;
            foreach (char ch in text) seed = unchecked((seed ^ ch) * 16777619u);
            return seed;
        }

        /// <summary>Bamboo (ruralBamboo, 128 by 512; one tile is 0.6 m of cane with its node half way): cane yellow, long grain strokes, green and dark spotting, the node's ring and the leaf sheath under it. The relief (a bump picture the page makes a normal map of) is left out.</summary>
        public static Canvas Bamboo()
        {
            const int w = 128, h = 512;
            var c = new Canvas(w, h);
            var random = new CampsLayout.Random(Hash("rural:bamboo"));
            double Rr(double a, double b) => a + (b - a) * random.Next();
            c.Fill(0xc4 / 255f, 0xb4 / 255f, 0x7c / 255f);
            for (int i = 0; i < 400; i++)
            {
                double x = Rr(0, w);
                double tone = random.Next();
                float alpha = (float)(tone > 0.5 ? Rr(0.1, 0.35) : Rr(0.1, 0.3));
                double width = Rr(0.6, 2);
                if (tone > 0.5) c.Rect(x, 0, width, h, 120 / 255f, 110 / 255f, 60 / 255f, alpha);
                else c.Rect(x, 0, width, h, 230 / 255f, 220 / 255f, 170 / 255f, alpha);
            }
            for (int i = 0; i < 30; i++)
            {
                float alpha = (float)Rr(0.08, 0.2);
                double x = Rr(0, w), y = Rr(0, h), pw = Rr(10, 60), ph = Rr(40, 200);
                c.Rect(x, y, pw, ph, 110 / 255f, 130 / 255f, 60 / 255f, alpha);
                double sx = Rr(0, w), sy = Rr(0, h), sw = Rr(1, 3), sh = Rr(2, 6);
                c.Rect(sx, sy, sw, sh, 60 / 255f, 50 / 255f, 30 / 255f, 0.25f);
            }
            double node = h / 2.0;
            c.Rect(0, node - 2, w, 4, 90 / 255f, 70 / 255f, 40 / 255f, 0.75f);
            c.Rect(0, node + 2, w, 5, 240 / 255f, 230 / 255f, 190 / 255f, 0.5f);
            c.GradientRect(0, node + 6, w, 34, node + 6, node + 40, new[] { 110 / 255f, 90 / 255f, 50 / 255f, 0.35f }, new[] { 110 / 255f, 90 / 255f, 50 / 255f, 0f });
            return c;
        }
    }
}
