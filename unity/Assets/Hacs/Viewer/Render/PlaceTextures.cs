using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The page's painted canvas textures, painted again on the CPU (render.js paintedTexture :888, buildField :989, buildOpenPlain :1157, daySky :1950).
    /// The JS draws them with a 2D canvas and Math.random, so they cannot be compared number for number: the recipe (the base colour, the strokes, their
    /// colours, sizes and alphas; the gradient's stops and the clouds' puffs) is the source's, the random draws are seeded, the look is matched by eye.
    /// </summary>
    public static class PlaceTextures
    {
        public const int GroundSize = 1024, SkyWidth = 1024, SkyHeight = 512;
        /// <summary>daySky's gradient stops (render.js :1954-1959): the golden reads them out of the source.</summary>
        public static readonly double[] SkyStopAt = { 0.0, 0.3, 0.44, 0.5, 1.0 };
        public static readonly int[] SkyStopColour = { 0x2e6cc2, 0x4f8fdb, 0x86b6e6, 0xcfe2f3, 0xdfe9f2 };
        /// <summary>The sky ball's radius (SphereGeometry(52, 32, 16)).</summary>
        public const double SkyRadius = 52;

        /// <summary>The ground's speckle: the base colour, then <paramref name="strokes"/> strokes 1 px wide and 2 to 6 tall in a colour that runs between the speckle's low and high with a random shade, 0.2 to 0.5 opaque.</summary>
        public static Texture2D Ground(int baseColour, int[] speckle, int strokes, int repeat, uint seed)
        {
            int w = GroundSize, h = GroundSize;
            var pixels = new Color32[w * h];
            var fill = new Color32((byte)(baseColour >> 16), (byte)(baseColour >> 8), (byte)baseColour, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = fill;
            var random = new ScatterRandom(seed);
            for (int stroke = 0; stroke < strokes; stroke++)
            {
                double shade = random.Next();
                double r = System.Math.Round(speckle[0] + shade * (speckle[1] - speckle[0])), g = System.Math.Round(speckle[2] + shade * (speckle[3] - speckle[2])), b = System.Math.Round(speckle[4] + shade * (speckle[5] - speckle[4]));
                double alpha = 0.2 + random.Next() * 0.3;
                int x = (int)(random.Next() * w), y = (int)(random.Next() * h);
                int tall = (int)System.Math.Round(2 + random.Next() * 4);
                for (int dy = 0; dy < tall; dy++)
                {
                    int yy = y + dy;
                    if (yy >= h) break;
                    // (the canvas's top row is the first of the texture's rows read top down: the texture's rows run bottom up)
                    int at = (h - 1 - yy) * w + x;
                    Color32 d = pixels[at];
                    pixels[at] = new Color32((byte)(r * alpha + d.r * (1 - alpha) + 0.5), (byte)(g * alpha + d.g * (1 - alpha) + 0.5), (byte)(b * alpha + d.b * (1 - alpha) + 0.5), 255);
                }
            }
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "HacsGround", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            texture.SetPixels32(pixels);
            texture.Apply(true);
            return texture;
        }

        /// <summary>daySky's canvas: a gradient from deep blue overhead to pale haze at the horizon (its stops, read from the source), soft white cloud as 18 clusters of 9 radial puffs.</summary>
        public static Texture2D Sky(uint seed)
        {
            int w = SkyWidth, h = SkyHeight;
            double[] stopAt = SkyStopAt;
            int[] stopColour = SkyStopColour;
            var pixels = new float[w * h * 3];
            for (int y = 0; y < h; y++)
            {
                double t = (y + 0.5) / h;
                int s = 0;
                while (s < stopAt.Length - 2 && t > stopAt[s + 1]) s++;
                double k = System.Math.Min(1, System.Math.Max(0, (t - stopAt[s]) / (stopAt[s + 1] - stopAt[s])));
                for (int c = 0; c < 3; c++)
                {
                    int shift = 16 - 8 * c;
                    double a = (stopColour[s] >> shift) & 255, b = (stopColour[s + 1] >> shift) & 255;
                    float v = (float)(a + (b - a) * k);
                    for (int x = 0; x < w; x++) pixels[(y * w + x) * 3 + c] = v;
                }
            }
            var random = new ScatterRandom(seed);
            for (int cluster = 0; cluster < 18; cluster++)
            {
                double cx = random.Next() * w, cy = h * (0.22 + random.Next() * 0.22), size = 25 + random.Next() * 55;
                for (int puff = 0; puff < 9; puff++)
                {
                    double px = cx + (random.Next() - 0.5) * size * 1.6, py = cy + (random.Next() - 0.5) * size * 0.3;
                    int x0 = System.Math.Max(0, (int)(cx - size * 2)), x1 = System.Math.Min(w - 1, (int)(cx + size * 2));
                    int y0 = System.Math.Max(0, (int)(cy - size)), y1 = System.Math.Min(h - 1, (int)(cy + size));
                    for (int y = y0; y <= y1; y++)
                    {
                        for (int x = x0; x <= x1; x++)
                        {
                            // the radial gradient from the puff's own centre (radius 0) out to the cluster's (radius size): 0.22 white at the middle, none at the rim
                            double d = System.Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                            double alpha = 0.22 * System.Math.Max(0, 1 - d / size);
                            if (alpha <= 0) continue;
                            int i = (y * w + x) * 3;
                            for (int c = 0; c < 3; c++) pixels[i + c] = (float)(255 * alpha + pixels[i + c] * (1 - alpha));
                        }
                    }
                }
            }
            var bytes = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 3;
                    // the canvas's top row is the texture's last
                    bytes[(h - 1 - y) * w + x] = new Color32((byte)(pixels[i] + 0.5f), (byte)(pixels[i + 1] + 0.5f), (byte)(pixels[i + 2] + 0.5f), 255);
                }
            }
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "HacsSky", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            texture.wrapModeV = TextureWrapMode.Clamp;
            texture.SetPixels32(bytes);
            texture.Apply(true);
            return texture;
        }
    }
}
