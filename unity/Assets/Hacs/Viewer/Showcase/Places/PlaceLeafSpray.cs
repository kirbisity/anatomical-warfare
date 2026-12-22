using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (live4) The round crowns' leaf sprays: an atlas of <see cref="Grid"/> x <see cref="Grid"/> sprays, each a few dozen of Poly Haven's scanned leaves (island_tree_01's
    /// leaf sheet, CC0) laid round a twig, stems inward, the under ones darker, each leaf its own light and a touch of its own hue, gaps between them. Made once when the
    /// first round crown is built, from the project's own scan: the page's drawn leaf atlas (flat grey ovals and sprigs) drew the crowns as clip-art at close range.
    /// The colour is the scan's, normalised to a grey of <see cref="Grey"/> so the kind's tints colour it as they colour the page's atlas; the mips keep the cut's
    /// coverage (an alpha-cut crown thins to nothing far away when its alpha is only averaged).
    /// </summary>
    internal static class PlaceLeafSpray
    {
        public const int Grid = 2;
        /// <summary>A tile's size (px), the leaves a spray, a leaf's length (a share of the tile), the hue each leaf may drift and the light the under leaves lose.</summary>
        public static int Tile = 512, Leaves = 46;
        public static float LeafLength = 0.2f, Hue = 0.12f, Under = 0.45f, Grey = 0.78f;

        private static Texture2D _atlas;

        // (the scan's leaves on its sheet, px from the top left: x0, y0, x1, y1, stem end first (0 at the bottom))
        private static readonly int[,] Sheet =
        {
            { 15, 20, 150, 410 }, { 170, 20, 345, 400 }, { 370, 30, 495, 370 }, { 530, 50, 665, 370 }, { 710, 20, 835, 425 },
            { 15, 640, 185, 1000 }, { 220, 590, 360, 1020 }, { 430, 615, 575, 1005 },
        };

        public static Texture2D Atlas()
        {
            if (_atlas != null) return _atlas;
            var source = ShowcaseForest.Load?.Invoke(ShowcaseForest.Root + "island_tree_01/island_tree_01_leaves_diff_1k.png", typeof(Texture)) as Texture;
            if (source == null) return null;
            Color32[] leaf = Read(source, out int sw, out int sh);
            // the scan's mean leaf colour, for the grey it is normalised to
            double mr = 0, mg = 0, mb = 0; int count = 0;
            for (int i = 0; i < leaf.Length; i += 7)
            {
                Color32 c = leaf[i];
                if (c.a < 200 || Pale(c)) continue;
                mr += c.r; mg += c.g; mb += c.b; count++;
            }
            if (count == 0) return null;
            var norm = new Vector3((float)(Grey * 255 * count / mr), (float)(Grey * 255 * count / mg), (float)(Grey * 255 * count / mb));
            int size = Tile * Grid;
            var px = new Color32[size * size];
            // (the gaps the leaves' own mean colour, alpha 0: the mips' edges fade to leaf, not to black)
            var gap = new Color32((byte)(Grey * 255), (byte)(Grey * 255), (byte)(Grey * 255), 0);
            for (int i = 0; i < px.Length; i++) px[i] = gap;
            var random = new System.Random(4021);
            for (int t = 0; t < Grid * Grid; t++)
            {
                int ox = (t % Grid) * Tile, oy = (t / Grid) * Tile;
                // a spray: a twig from near one side across the tile, the leaves on it and round its end; the first drawn under the rest
                float twig = (float)(random.NextDouble() * Mathf.PI * 2);
                var start = new Vector2(0.5f, 0.5f) - new Vector2(Mathf.Cos(twig), Mathf.Sin(twig)) * 0.32f;
                var end = new Vector2(0.5f, 0.5f) + new Vector2(Mathf.Cos(twig), Mathf.Sin(twig)) * 0.2f;
                int leaves = Leaves + random.Next(-6, 7);
                for (int k = 0; k < leaves; k++)
                {
                    float along = (float)random.NextDouble();
                    Vector2 stem = Vector2.Lerp(start, end, along) + new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 0.12f;
                    // (the leaf points out from the twig, toward its end farther along it)
                    Vector2 out_ = (stem - new Vector2(0.5f, 0.5f)).normalized;
                    Vector2 along_ = (end - start).normalized;
                    Vector2 way = (out_ * 0.8f + along_ * (0.2f + along) + new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 1.1f).normalized;
                    float length = LeafLength * (0.7f + 0.5f * (float)random.NextDouble()) * (1.1f - 0.3f * along);
                    float under = (float)k / leaves;
                    float light = (1f - Under + Under * under) * (0.82f + 0.36f * (float)random.NextDouble());
                    float hue = ((float)random.NextDouble() * 2f - 1f) * Hue;
                    Stamp(px, size, ox, oy, leaf, sw, sh, random.Next(Sheet.GetLength(0)), stem * Tile, way, length * Tile, light, hue, norm);
                }
            }
            _atlas = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = "round_leaf_sprays", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            _atlas.SetPixels32(px);
            _atlas.Apply(true, false);
            KeepCoverage(_atlas, 0.5f);
            _atlas.Apply(false, true);
            return _atlas;
        }

        private static bool Pale(Color32 c) => c.r > 200 && c.g > 200 && c.b > 200;

        private static Color32[] Read(Texture source, out int w, out int h)
        {
            w = source.width; h = source.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            copy.Apply(false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] px = copy.GetPixels32();
            Object.DestroyImmediate(copy);
            return px;
        }

        // one scanned leaf (sheet rect <paramref name="which"/>, its stem at the rect's bottom) laid with its stem at <paramref name="at"/> (tile px), pointing <paramref name="way"/>
        private static void Stamp(Color32[] px, int size, int ox, int oy, Color32[] leaf, int sw, int sh, int which, Vector2 at, Vector2 way, float length, float light, float hue, Vector3 norm)
        {
            int x0 = Sheet[which, 0], y0 = Sheet[which, 1], x1 = Sheet[which, 2], y1 = Sheet[which, 3];
            float lw = x1 - x0, lh = y1 - y0, scale = length / lh;
            Vector2 side = new Vector2(way.y, -way.x);
            float halfW = lw * scale * 0.5f;
            // the leaf's box in the tile
            Vector2 a = at - side * halfW, b = at + side * halfW, c = a + way * length, d = b + way * length;
            int bx0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(Mathf.Min(a.x, b.x), Mathf.Min(c.x, d.x)))), bx1 = Mathf.Min(Tile - 1, Mathf.CeilToInt(Mathf.Max(Mathf.Max(a.x, b.x), Mathf.Max(c.x, d.x))));
            int by0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y)))), by1 = Mathf.Min(Tile - 1, Mathf.CeilToInt(Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y))));
            float rGain = norm.x * light * (1f + hue * 0.6f), gGain = norm.y * light, bGain = norm.z * light * (1f - hue);
            for (int y = by0; y <= by1; y++)
                for (int x = bx0; x <= bx1; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - at;
                    float u = Vector2.Dot(p, side) / scale + lw * 0.5f, v = Vector2.Dot(p, way) / scale;
                    if (u < 0 || u >= lw || v < 0 || v >= lh) continue;
                    // (the sheet's rows run top down; the stem is at the rect's bottom, v = 0)
                    int sx = x0 + (int)u, sy = y1 - (int)v;
                    Color32 s = leaf[(sh - 1 - sy) * sw + sx];
                    if (s.a < 128 || Pale(s)) continue;
                    int i = (oy + y) * size + ox + x;
                    px[i] = new Color32((byte)Mathf.Clamp(s.r * rGain, 0, 255), (byte)Mathf.Clamp(s.g * gGain, 0, 255), (byte)Mathf.Clamp(s.b * bGain, 0, 255), 255);
                }
        }

        // each mip's alpha scaled so the share of its texels past the cut is the top level's
        private static void KeepCoverage(Texture2D t, float cut)
        {
            float want = Covered(t.GetPixels32(0), cut, 1f);
            for (int m = 1; m < t.mipmapCount; m++)
            {
                Color32[] px = t.GetPixels32(m);
                float lo = 1f, hi = 8f;
                for (int step = 0; step < 14; step++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (Covered(px, cut, mid) < want) lo = mid; else hi = mid;
                }
                for (int i = 0; i < px.Length; i++) px[i].a = (byte)Mathf.Min(255, px[i].a * hi);
                t.SetPixels32(px, m);
            }
        }

        private static float Covered(Color32[] px, float cut, float scale)
        {
            int n = 0, limit = Mathf.CeilToInt(cut * 255f);
            foreach (Color32 c in px) if (c.a * scale >= limit) n++;
            return (float)n / px.Length;
        }
    }
}
