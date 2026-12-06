using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Colosseum
{
    /// <summary>
    /// The painted and worked surfaces of the Colosseum's kit and stone (slice C1), each made once as textures: the scutum's face as the page paints it
    /// (arenaview.js paintShield: the red field, two gilt border lines, the laurel round the boss, Jupiter's thunderbolts) with the wings the references give it,
    /// the gilt as metal that takes the sun; the bronze's repoussé; the visor's pierced grille; the balustrade's inscriptions (arena.js's texts) cut and
    /// painted red. Decorative (D30).
    /// </summary>
    public static class KitPaint
    {
        /// <summary>A grey picture drawn shape by shape, each kept where it is the greatest (y up).</summary>
        public sealed class Mask
        {
            public readonly int W, H;
            public readonly float[] V;
            public Mask(int w, int h) { W = w; H = h; V = new float[w * h]; }

            private void Splat(float x0, float y0, float x1, float y1, System.Func<float, float, float> distance, float gain = 1f)
            {
                int ax = Mathf.Max(0, Mathf.FloorToInt(x0) - 1), bx = Mathf.Min(W - 1, Mathf.CeilToInt(x1) + 1);
                int ay = Mathf.Max(0, Mathf.FloorToInt(y0) - 1), by = Mathf.Min(H - 1, Mathf.CeilToInt(y1) + 1);
                for (int y = ay; y <= by; y++)
                    for (int x = ax; x <= bx; x++)
                    {
                        float v = Mathf.Clamp01(0.5f - distance(x + 0.5f, y + 0.5f)) * gain;
                        if (v > V[y * W + x]) V[y * W + x] = v;
                    }
            }

            /// <summary>An ellipse of half axes a, b turned by <paramref name="turn"/>.</summary>
            public void Ellipse(float cx, float cy, float a, float b, float turn, float gain = 1f)
            {
                float c = Mathf.Cos(turn), s = Mathf.Sin(turn), r = Mathf.Max(a, b);
                Splat(cx - r, cy - r, cx + r, cy + r, (x, y) =>
                {
                    float dx = x - cx, dy = y - cy, u = (dx * c + dy * s) / a, v = (-dx * s + dy * c) / b;
                    return (Mathf.Sqrt(u * u + v * v) - 1f) * Mathf.Min(a, b);
                }, gain);
            }

            /// <summary>A line of a width, its ends round.</summary>
            public void Line(float x0, float y0, float x1, float y1, float width, float gain = 1f)
            {
                float r = width * 0.5f, ex = x1 - x0, ey = y1 - y0, l2 = Mathf.Max(1e-6f, ex * ex + ey * ey);
                Splat(Mathf.Min(x0, x1) - r, Mathf.Min(y0, y1) - r, Mathf.Max(x0, x1) + r, Mathf.Max(y0, y1) + r, (x, y) =>
                {
                    float t = Mathf.Clamp01(((x - x0) * ex + (y - y0) * ey) / l2), dx = x - (x0 + ex * t), dy = y - (y0 + ey * t);
                    return Mathf.Sqrt(dx * dx + dy * dy) - r;
                }, gain);
            }

            public void Path(float width, float gain, params float[] xy) { for (int i = 0; i + 3 < xy.Length; i += 2) Line(xy[i], xy[i + 1], xy[i + 2], xy[i + 3], width, gain); }

            /// <summary>A rectangle's outline.</summary>
            public void Frame(float x, float y, float w, float h, float width) => Path(width, 1f, x, y, x + w, y, x + w, y + h, x, y + h, x, y);

            /// <summary>A ring (a hollow circle) of a width.</summary>
            public void Ring(float cx, float cy, float radius, float width, float gain = 1f)
            {
                float r = radius + width;
                Splat(cx - r, cy - r, cx + r, cy + r, (x, y) => Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - radius) - width * 0.5f, gain);
            }

            /// <summary>The picture softened (a box, <paramref name="times"/> over).</summary>
            public float[] Soft(int radius, int times)
            {
                float[] from = (float[])V.Clone(), to = new float[V.Length];
                for (int pass = 0; pass < times * 2; pass++)
                {
                    bool across = pass % 2 == 0;
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                        {
                            float sum = 0f;
                            for (int k = -radius; k <= radius; k++)
                            {
                                int xx = across ? (x + k + W) % W : x, yy = across ? y : (y + k + H) % H;
                                sum += from[yy * W + xx];
                            }
                            to[y * W + x] = sum / (radius * 2 + 1);
                        }
                    (from, to) = (to, from);
                }
                return from;
            }
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
            }
        }

        // smooth noise of a cell size (px), wrapped at the picture's edge
        private static float Noise(float x, float y, float cell, int seed, int wrapX, int wrapY)
        {
            float fx = x / cell, fy = y / cell;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy), nx = Mathf.Max(1, Mathf.RoundToInt(wrapX / cell)), ny = Mathf.Max(1, Mathf.RoundToInt(wrapY / cell));
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            float At(int i, int j) => Hash(((i % nx) + nx) % nx, ((j % ny) + ny) % ny, seed);
            return Mathf.Lerp(Mathf.Lerp(At(x0, y0), At(x0 + 1, y0), tx), Mathf.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), tx), ty);
        }

        private static Texture2D Make(string name, int w, int h, Color32[] pixels, bool linear, bool repeat)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, linear) { name = name, hideFlags = HideFlags.DontSave, wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, anisoLevel = 8, filterMode = FilterMode.Trilinear };
            t.SetPixels32(pixels);
            t.Apply(true, true);
            return t;
        }

        /// <summary>A height's slopes as a normal map (x in red, y in green, alpha one: read as it is where normals are not swizzled, and as the swizzled kind too).</summary>
        public static Texture2D Normals(string name, float[] height, int w, int h, float depth, bool repeat)
        {
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int xa = repeat ? (x + w - 1) % w : Mathf.Max(0, x - 1), xb = repeat ? (x + 1) % w : Mathf.Min(w - 1, x + 1);
                    int ya = repeat ? (y + h - 1) % h : Mathf.Max(0, y - 1), yb = repeat ? (y + 1) % h : Mathf.Min(h - 1, y + 1);
                    var n = new Vector3((height[y * w + xa] - height[y * w + xb]) * depth, (height[ya * w + x] - height[yb * w + x]) * depth, 1f).normalized;
                    pixels[y * w + x] = new Color32((byte)(n.x * 127.5f + 127.5f), (byte)(n.y * 127.5f + 127.5f), (byte)(n.z * 127.5f + 127.5f), 255);
                }
            return Make(name, w, h, pixels, true, repeat);
        }

        private static Color32 C(Color c, float a = 1f) => new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), (byte)(Mathf.Clamp01(a) * 255f));

        /// <summary>The scutum's face: its colour, its metal (red) and smoothness (alpha), and the gilt's relief.</summary>
        public static (Texture2D colour, Texture2D metal, Texture2D normal) Scutum(KitLook k, float width, float height)
        {
            int w = 512, h = Mathf.RoundToInt(512 * height / width);
            var gilt = new Mask(w, h);
            // paintShield: the two border lines
            gilt.Frame(w * 0.06f, h * 0.04f, w * 0.88f, h * 0.92f, w * 0.035f);
            gilt.Frame(w * 0.11f, h * 0.07f, w * 0.78f, h * 0.86f, w * 0.012f);
            // the laurel: two branches of leaves round the boss, their stem a thin ring
            float radius = w * 0.25f, cx = w * 0.5f, cy = h * 0.5f;
            const int leaves = 30;
            for (int leaf = 0; leaf < leaves; leaf++)
            {
                float a = leaf / (float)leaves * Mathf.PI * 2f, lean = leaf % 2 == 1 ? 0.62f : -0.62f;
                float out2 = leaf % 2 == 1 ? 1.07f : 0.93f;
                gilt.Ellipse(cx + Mathf.Cos(a) * radius * out2, cy + Mathf.Sin(a) * radius * 1.15f * out2, w * 0.034f, w * 0.0125f, a + Mathf.PI * 0.5f + lean);
            }
            for (int i = 0; i < 64; i++)
            {
                float a = i / 64f * Mathf.PI * 2f, b = (i + 1) / 64f * Mathf.PI * 2f;
                gilt.Line(cx + Mathf.Cos(a) * radius, cy + Mathf.Sin(a) * radius * 1.15f, cx + Mathf.Cos(b) * radius, cy + Mathf.Sin(b) * radius * 1.15f, w * 0.006f);
            }
            // Jupiter's thunderbolts above and below: the spindle, its barbed ends, the jagged bolts off it, and a wing to each side
            foreach (float y in new[] { h * 0.2f, h * 0.8f })
            {
                float turn = y > cy ? 1f : -1f;    // (the wings sweep away from the boss)
                gilt.Ellipse(cx, y, w * 0.02f, h * 0.085f, 0f);
                foreach (float end in new[] { -1f, 1f })
                {
                    float tip = y + end * h * 0.105f;
                    gilt.Path(w * 0.012f, 1f, cx - w * 0.035f, tip - end * h * 0.03f, cx, tip, cx + w * 0.035f, tip - end * h * 0.03f);
                    foreach (float side in new[] { -1f, 1f })
                        gilt.Path(w * 0.011f, 1f, cx + side * w * 0.02f, y + end * h * 0.012f, cx + side * w * 0.075f, y + end * h * 0.035f, cx + side * w * 0.05f, y + end * h * 0.048f, cx + side * w * 0.115f, y + end * h * 0.082f);
                }
                foreach (float side in new[] { -1f, 1f })
                    for (int feather = 0; feather < 5; feather++)
                    {
                        float angle = (-8f + feather * 13f) * Mathf.Deg2Rad * turn, length = w * (0.27f - 0.032f * feather);
                        float rx = cx + side * w * 0.045f, ry = y + turn * feather * h * 0.004f;
                        float dx = side * Mathf.Cos(angle), dy = Mathf.Sin(angle);
                        gilt.Ellipse(rx + dx * length * 0.5f, ry + dy * length * 0.5f, length * 0.5f, w * 0.013f, Mathf.Atan2(dy, dx));
                    }
                gilt.Ring(cx, y, w * 0.03f, w * 0.01f);
            }
            float[] soft = gilt.Soft(2, 1);
            var colour = new Color32[w * h]; var metal = new Color32[w * h]; var relief = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float g = gilt.V[i];
                    // the paint: worn where it has been struck and scraped, dusted with sand toward its foot
                    float grain = Noise(x, y, 4f, 3, w, h), blotch = Noise(x, y, 46f, 5, w, h), streak = Noise(x * 6f, y * 0.35f, 9f, 7, w * 6, h);
                    float wear = Mathf.SmoothStep(0.62f, 0.9f, blotch * 0.55f + streak * 0.5f + grain * 0.1f) * k.ShieldWear;
                    float dust = Mathf.Clamp01((1f - y / (float)h * 3.2f)) * k.ShieldDust * (0.5f + 0.5f * blotch);
                    Color field = k.ShieldField * (0.82f + 0.3f * blotch + 0.08f * grain);
                    field = Color.Lerp(field, k.ShieldWood, wear * 0.75f);
                    Color leaf = k.ShieldGilt * (0.86f + 0.2f * grain);
                    float kept = g * (1f - wear * 0.6f);
                    Color c = Color.Lerp(field, leaf, kept);
                    c = Color.Lerp(c, k.ShieldDustColour, dust);
                    colour[i] = C(c);
                    float smooth = Mathf.Lerp(Mathf.Lerp(k.ShieldSmooth, 0.12f, wear), k.GiltSmooth * (0.85f + 0.15f * grain), kept) * (1f - dust * 0.8f);
                    metal[i] = C(new Color(kept * (1f - dust), 0f, 0f), smooth);
                    relief[i] = soft[i] * 1f + grain * 0.04f - wear * 0.25f;
                }
            return (Make("Scutum face", w, h, colour, false, false), Make("Scutum metal", w, h, metal, true, false), Normals("Scutum relief", relief, w, h, k.GiltRelief, false));
        }

        /// <summary>The bronze's repoussé, a tile that repeats: a boss in a ring between beaded bands, a running wave under them. Colour (the hollows gone dark), metal and smoothness, relief.</summary>
        public static (Texture2D colour, Texture2D metal, Texture2D normal) Repousse(KitLook k)
        {
            const int n = 256;
            var m = new Mask(n, n);
            m.Ellipse(n * 0.5f, n * 0.56f, n * 0.13f, n * 0.13f, 0f);
            m.Ring(n * 0.5f, n * 0.56f, n * 0.22f, n * 0.035f, 0.7f);
            for (int i = 0; i < 8; i++) { float a = i / 8f * Mathf.PI * 2f + 0.39f; m.Ellipse(n * 0.5f + Mathf.Cos(a) * n * 0.33f, n * 0.56f + Mathf.Sin(a) * n * 0.33f, n * 0.05f, n * 0.022f, a + 1.2f, 0.75f); }
            // the beaded band along the tile's foot (and so its head), and the wave above it
            m.Line(-4f, n * 0.03f, n + 4f, n * 0.03f, n * 0.03f, 0.9f);
            m.Line(-4f, n * 0.15f, n + 4f, n * 0.15f, n * 0.03f, 0.9f);
            for (int i = 0; i < 8; i++) m.Ellipse((i + 0.5f) * n / 8f, n * 0.09f, n * 0.035f, n * 0.035f, 0f);
            float[] soft = m.Soft(3, 2);
            var colour = new Color32[n * n]; var metal = new Color32[n * n]; var relief = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    float hi = soft[i], grain = Noise(x, y, 3f, 11, n, n), blotch = Noise(x, y, 40f, 13, n, n);
                    // (the hollows keep the dirt and the patina; the heights are rubbed bright)
                    float low = Mathf.Clamp01(1f - hi * 2.2f) * (0.55f + 0.45f * blotch);
                    Color c = Color.Lerp(Color.white, k.Patina, low * k.PatinaShare) * (0.9f + 0.16f * grain);
                    colour[i] = C(c);
                    metal[i] = C(new Color(1f - low * 0.35f, 0f, 0f), Mathf.Lerp(1f, 0.45f, low) * (0.88f + 0.12f * grain));
                    relief[i] = hi + grain * 0.03f;
                }
            return (Make("Bronze worked", n, n, colour, false, true), Make("Bronze metal", n, n, metal, true, true), Normals("Bronze relief", relief, n, n, k.Emboss, true));
        }

        /// <summary>The visor's grille: a plate pierced with rows of round holes (dark through them), a rim round it.</summary>
        public static (Texture2D colour, Texture2D metal, Texture2D normal) Grille(KitLook k)
        {
            const int n = 256;
            var holes = new Mask(n, n);
            const int rows = 9;
            float pitch = n / (float)rows;
            for (int j = 0; j < rows; j++)
                for (int i = -1; i <= rows; i++)
                {
                    float x = (i + 0.5f + (j % 2) * 0.5f) * pitch, y = (j + 0.5f) * pitch;
                    float fromMiddle = new Vector2(x - n * 0.5f, y - n * 0.5f).magnitude;
                    if (fromMiddle > n * 0.4f) continue;
                    holes.Ellipse(x, y, pitch * 0.33f, pitch * 0.33f, 0f);
                }
            float[] soft = holes.Soft(2, 1);
            var colour = new Color32[n * n]; var metal = new Color32[n * n]; var relief = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    float hole = holes.V[i], grain = Noise(x, y, 3f, 17, n, n);
                    float rim = Mathf.SmoothStep(n * 0.4f, n * 0.47f, new Vector2(x - n * 0.5f, y - n * 0.5f).magnitude);
                    colour[i] = C(Color.Lerp(k.Grille * (0.85f + 0.3f * grain), new Color(0.015f, 0.012f, 0.01f), hole));
                    metal[i] = C(new Color(1f - hole, 0f, 0f), Mathf.Lerp(0.55f, 0.05f, hole));
                    relief[i] = rim * 1.2f - soft[i];
                }
            return (Make("Grille", n, n, colour, false, false), Make("Grille metal", n, n, metal, true, false), Normals("Grille relief", relief, n, n, 3f, false));
        }

        // ---- the balustrade's inscriptions

        // Roman capitals as strokes on a field 4 wide and 6 high (x, y pairs; a new stroke after NaN)
        private const float _ = float.NaN;
        private static readonly Dictionary<char, float[]> Letters = new Dictionary<char, float[]>
        {
            ['A'] = new[] { 0, 0, 2, 6, 4, 0, _, _, 0.8f, 2.2f, 3.2f, 2.2f },
            ['B'] = new[] { 0, 0, 0, 6, 2.6f, 6, 3.5f, 5.2f, 3.5f, 4, 2.6f, 3.2f, 0, 3.2f, _, _, 2.6f, 3.2f, 3.8f, 2.4f, 3.8f, 0.9f, 2.8f, 0, 0, 0 },
            ['C'] = new[] { 3.8f, 5, 2.8f, 6, 1.4f, 6, 0.2f, 4.6f, 0.2f, 1.4f, 1.4f, 0, 2.8f, 0, 3.8f, 1 },
            ['D'] = new[] { 0, 0, 0, 6, 2.2f, 6, 3.7f, 4.6f, 3.7f, 1.4f, 2.2f, 0, 0, 0 },
            ['E'] = new[] { 3.4f, 6, 0, 6, 0, 0, 3.4f, 0, _, _, 0, 3.1f, 2.6f, 3.1f },
            ['F'] = new[] { 3.4f, 6, 0, 6, 0, 0, _, _, 0, 3.1f, 2.6f, 3.1f },
            ['G'] = new[] { 3.8f, 5, 2.8f, 6, 1.4f, 6, 0.2f, 4.6f, 0.2f, 1.4f, 1.4f, 0, 2.8f, 0, 3.8f, 1, 3.8f, 2.6f, 2.4f, 2.6f },
            ['I'] = new[] { 2f, 0, 2, 6 },
            ['L'] = new[] { 0, 6, 0, 0, 3.4f, 0 },
            ['M'] = new[] { 0, 0, 0.5f, 6, 2, 1.6f, 3.5f, 6, 4, 0 },
            ['N'] = new[] { 0, 0, 0, 6, 3.8f, 0, 3.8f, 6 },
            ['O'] = new[] { 1.4f, 0, 0.2f, 1.4f, 0.2f, 4.6f, 1.4f, 6, 2.6f, 6, 3.8f, 4.6f, 3.8f, 1.4f, 2.6f, 0, 1.4f, 0 },
            ['Q'] = new[] { 1.4f, 0, 0.2f, 1.4f, 0.2f, 4.6f, 1.4f, 6, 2.6f, 6, 3.8f, 4.6f, 3.8f, 1.4f, 2.6f, 0, 1.4f, 0, _, _, 2.4f, 1.2f, 4.2f, -0.8f },
            ['R'] = new[] { 0, 0, 0, 6, 2.6f, 6, 3.6f, 5.2f, 3.6f, 3.8f, 2.6f, 3, 0, 3, _, _, 2, 3, 3.9f, 0 },
            ['S'] = new[] { 3.6f, 5.1f, 2.7f, 6, 1.2f, 6, 0.3f, 5, 0.3f, 4, 1.2f, 3.2f, 2.8f, 2.8f, 3.7f, 2, 3.7f, 1, 2.8f, 0, 1.2f, 0, 0.2f, 0.9f },
            ['T'] = new[] { 0, 6, 4, 6, _, _, 2, 6, 2, 0 },
            ['V'] = new[] { 0f, 6, 2, 0, 4, 6 },
            ['X'] = new[] { 0, 0, 4, 6, _, _, 0, 6, 4, 0 },
        };

        /// <summary>A line of capitals centred on <paramref name="cx"/>. With <paramref name="most"/>, a line wider than it is squeezed sideways to fit, as the page fits its own (arena.js: fit = min(1, (w - 50) / the text's width), the context scaled by it sideways only).</summary>
        private static void Write(Mask m, string text, float cx, float baseline, float tall, float width, float most = 0f)
        {
            float unit = tall / 6f, step = unit * 5.3f, total = 0f;
            foreach (char ch in text) total += ch == ' ' ? step * 0.55f : ch == '·' ? step * 0.7f : ch == 'I' ? step * 0.62f : step;
            float fit = most > 0f ? Mathf.Min(1f, most / total) : 1f, high = unit;
            unit *= fit; step *= fit; total *= fit;
            float x = cx - total * 0.5f;
            foreach (char ch in text)
            {
                if (ch == ' ') { x += step * 0.55f; continue; }
                if (ch == '·') { m.Ellipse(x + step * 0.3f, baseline + tall * 0.5f, width * 0.9f, width * 0.9f, 0f); x += step * 0.7f; continue; }
                if (!Letters.TryGetValue(ch, out float[] s)) { x += step; continue; }
                float shift = ch == 'I' ? -unit * 1.2f : 0f;
                for (int i = 0; i + 3 < s.Length; i += 2)
                {
                    if (float.IsNaN(s[i]) || float.IsNaN(s[i + 2])) continue;
                    m.Line(x + shift + s[i] * unit, baseline + s[i + 1] * high, x + shift + s[i + 2] * unit, baseline + s[i + 3] * high, width);
                }
                x += ch == 'I' ? step * 0.62f : step;
            }
        }

        /// <summary>The page's balustrade texts (arena.js), two lines a slab.</summary>
        public static readonly string[][] Texts =
        {
            new[] { "SENATORIBVS · LOC · XXIII", "EQVITIBVS · ROMANIS" },
            new[] { "C · CAELIO · RVFO · V · C", "LOCA · ASSIGNATA · CVNEI · IV" },
            new[] { "ARVALIBVS · FRATRIBVS", "T · FLAVIO · AVG · LIB" },
        };

        /// <summary>
        /// The balustrade's marble slabs, three side by side, each with its two lines cut in and painted red, a moulded frame round it; stained and chipped.
        /// The picture's rows are rolled by <paramref name="roll"/> (a share of its height: where the wall's own uv starts).
        /// </summary>
        public static (Texture2D colour, Texture2D normal) Inscribed(ColosseumLook look, float roll)
        {
            const int w = 2048, h = 256;
            var cut = new Mask(w, h); var frame = new Mask(w, h);
            int slab = w / Texts.Length;
            for (int i = 0; i < Texts.Length; i++)
            {
                float x0 = i * slab, cx = x0 + slab * 0.5f;
                // (V3c: each line kept inside its own slab's frame. Unfitted, a line was up to 1.7 slabs wide and ran over its neighbours': the doubled lettering)
                Write(cut, Texts[i][0], cx, h * 0.56f, h * 0.2f, h * 0.026f, slab * 0.8f);
                Write(cut, Texts[i][1], cx, h * 0.24f, h * 0.2f, h * 0.026f, slab * 0.8f);
                frame.Frame(x0 + slab * 0.035f, h * 0.1f, slab * 0.93f, h * 0.8f, h * 0.03f);
                frame.Line(x0, 0f, x0, h, h * 0.035f);      // (the joint between two slabs)
            }
            float[] softCut = cut.Soft(1, 1), softFrame = frame.Soft(2, 1);
            var colour = new Color32[w * h]; var relief = new float[w * h];
            int shift = Mathf.RoundToInt(Mathf.Repeat(roll, 1f) * h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, o = ((y + shift) % h) * w + x;
                    float grain = Noise(x, y, 3f, 21, w, h), vein = Noise(x * 0.5f, y * 2.2f, 26f, 23, w, h * 2), blotch = Noise(x, y, 90f, 25, w, h);
                    // the marble: veined, streaked down from the coping, dirtier toward its foot
                    float streak = Mathf.SmoothStep(0.5f, 0.85f, Noise(x, y * 0.12f, 12f, 27, w, h)) * (y / (float)h) * 0.6f;
                    float dirt = Mathf.Clamp01(look.SlabDirt * (0.35f + 0.5f * blotch + streak + (1f - y / (float)h) * 0.25f));
                    Color c = look.Slab * (0.9f + 0.12f * grain - 0.14f * Mathf.SmoothStep(0.55f, 0.75f, vein));
                    c = Color.Lerp(c, look.SlabStain, dirt);
                    float letter = cut.V[i];
                    c = Color.Lerp(c, look.Rubric * (0.8f + 0.3f * grain), letter * (0.55f + 0.45f * Mathf.SmoothStep(0.25f, 0.6f, blotch + grain * 0.3f)));
                    c *= 1f - 0.35f * frame.V[i];
                    colour[o] = C(c);
                    relief[o] = -softCut[i] * 1.2f - softFrame[i] * 0.8f + grain * 0.05f;
                }
            return (Make("Balustrade", w, h, colour, false, true), Normals("Balustrade relief", relief, w, h, 3f, true));
        }
    }
}
