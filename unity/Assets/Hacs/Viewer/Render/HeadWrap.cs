using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The Ming soldier's cloth head wrap (the owner, 12-19; ref-ming headwrap photos): a madder cotton turban wound round the skull in horizontal folds,
    /// low on the brow, a round cloth-covered topknot on the crown over a twisted band, the cloth hanging from under the turban past both cheeks and the
    /// ears to the nape as a hood, its two ends knotted under the chin and hanging down the chest. Built here in the bake's axes (+x the face, y up, the
    /// head's centre at the origin, sized by the look's head radius) in place of the baked wrap, as the douli is (<see cref="HelmetLookDress.DouliShell"/>):
    /// rigid on the head, matte cotton (metalness 0, roughness 0.85), its weave a tiling normal map made here (<see cref="WeaveNormal"/>, the piece's sheet
    /// <see cref="Sheet"/>), on a uv of about 6 cm a tile; the map's mips take the weave away at a distance, so it never shimmers.
    /// </summary>
    public static class HeadWrap
    {
        /// <summary>The piece's sheet name: the cotton weave (no albedo or orm: the shader's white stand-ins).</summary>
        public const string Sheet = "hacs:cottonWeave";
        private const float Tile = 0.06f;
        private const byte Rough = 85, Metal = 0;

        public static void Shell(HelmetLooks looks, int index, string colourHex)
        {
            HelmetPiece p = looks.File.Pieces[index];
            float r = (float)looks.RadiusOf(HelmetLookDress.LookOf(p.Key, p.Group));
            if (r < 0.07f || r > 0.13f) r = 0.098f;
            Color32 cloth = Hex(colourHex, new Color32(142, 41, 39, 0));
            int dropped = 0;
            for (int t = 0; t + 2 < p.Indices.Length; t += 3) dropped++;
            p.Indices = new int[0];
            p.Exact = null;
            p.Mode = HelmetMeshFile.ModeSheet;
            p.Sheet = Sheet;
            p.Relief = 100;
            p.Flags &= ~1;

            var mesh = new ShellDecal.Mesh();
            var uvs = new List<Vector2>();
            Turban(mesh, uvs, r, cloth);
            Topknot(mesh, uvs, r, cloth);
            Hood(mesh, uvs, r, cloth);
            Knot(mesh, uvs, r, cloth);
            Tail(mesh, uvs, r, cloth, 1);
            Tail(mesh, uvs, r, cloth, -1);
            HelmetLookDress.Append(looks, index, mesh, uvs);
            lock (HelmetLookDress.Log) HelmetLookDress.Log[p.Key] = "head wrap: the bake's " + dropped + " triangles replaced, head radius " + r.ToString("F3") + ", " + mesh.Count + " points";
        }

        // ---- the parts (r the head radius) ---------------------------------------------------------------------------------------------------------

        // the turban's lower edge, low on the brow in front and lower behind, round the nape
        private static float Brow(float r, float th) => Mathf.Lerp(0.32f * r, -0.3f * r, (1 - Mathf.Cos(th)) / 2);
        private static float CrownY(float r) => 1.18f * r;

        /// <summary>The turban: a rounded dome a little larger than the skull, near upright at its sides, six fold ridges wound round it a little aslant.</summary>
        private static void Turban(ShellDecal.Mesh mesh, List<Vector2> uvs, float r, Color32 cloth)
        {
            const int around = 40, up = 36;
            float rx = 1.2f * r, rz = 1.08f * r, top = CrownY(r);
            Grid(mesh, uvs, around, up, (a, k) =>
            {
                float th = 2 * Mathf.PI * a / around, t = k / (float)up;
                float phi = t * Mathf.PI / 2;
                float y0 = Brow(r, th) - 0.03f * r;
                float y = y0 + (top - y0) * Mathf.Sin(phi);
                float folds = 0.75f;
                float ridge = t < folds ? Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * 6 * t / folds + 0.35f * Mathf.Cos(th))), 0.6f) * (1 - Smooth(folds * 0.8f, folds, t)) : 0;
                float swell = (1 + 0.05f * Mathf.Sin(Mathf.PI * t)) * (1 + 0.035f * ridge) * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(phi)), 0.6f);
                return new Vector3(Mathf.Cos(th) * rx * swell, y, Mathf.Sin(th) * rz * swell);
            }, (a, k) => new Vector2(2 * Mathf.PI * a / around * r * 1.1f / Tile, k / (float)up * (top - 0.1f * r) / Tile),
            (a, k) =>
            {
                float t = k / (float)up;
                float ridge = t < 0.75f ? Mathf.Abs(Mathf.Sin(Mathf.PI * 6 * t / 0.75f + 0.35f * Mathf.Cos(2 * Mathf.PI * a / around))) : 1;
                return Shade(cloth, 0.8f + 0.2f * ridge);
            }, v => v - Vector3.up * 0.2f * r, false);
        }

        /// <summary>The topknot: a round cloth ball on the crown over a twisted band.</summary>
        private static void Topknot(ShellDecal.Mesh mesh, List<Vector2> uvs, float r, Color32 cloth)
        {
            float top = CrownY(r);
            // (over the man's own topknot, which the wrap lets through on top (HairCards.BackHairHats): a knot of 0.24 by 0.3 head radii, some 0.4 over the
            // crown and a little behind it, the cloth ball a little larger all round)
            var ball = new Vector3(-0.2f * r, top + 0.34f * r, 0);
            var br = new Vector3(0.4f, 0.44f, 0.38f) * r;
            const int around = 20, up = 12;
            Grid(mesh, uvs, around, up, (a, k) =>
            {
                float th = 2 * Mathf.PI * a / around, ph = Mathf.PI * (1 - k / (float)up);
                // (gathered in pleats toward its top)
                float pleat = 1 + 0.04f * Mathf.Sin(th * 7) * Mathf.Sin(ph);
                return ball + Vector3.Scale(new Vector3(Mathf.Cos(th) * Mathf.Sin(ph), -Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph)), br) * pleat;
            }, (a, k) => new Vector2(a / (float)around * 2 * Mathf.PI * br.x / Tile, k / (float)up * Mathf.PI * br.y / Tile), (a, k) => cloth, v => v - ball, false);
            var band = new Vector3(-0.17f * r, top - 0.02f * r, 0);
            float major = 0.3f * r, minor = 0.09f * r;
            const int round = 28, tube = 8;
            Grid(mesh, uvs, round, tube, (a, k) =>
            {
                float u = 2 * Mathf.PI * a / round, w = 2 * Mathf.PI * k / tube;
                float m = minor * (1 + 0.28f * Mathf.Sin(u * 9 + w * 2));
                var way = new Vector3(Mathf.Cos(u), 0, Mathf.Sin(u));
                return band + way * (major + m * Mathf.Cos(w)) + Vector3.up * m * Mathf.Sin(w);
            }, (a, k) => new Vector2(a / (float)round * 2 * Mathf.PI * major / Tile, k / (float)tube * 2 * Mathf.PI * minor / Tile),
            (a, k) => Shade(cloth, 0.85f + 0.15f * Mathf.Sin(2 * Mathf.PI * a / round * 9)), v =>
            {
                Vector3 flat = new Vector3(v.x - band.x, 0, v.z - band.z).normalized * major;
                return v - (band + flat);
            }, false);
        }

        /// <summary>The hood: the cloth from under the turban down past the cheeks and ears to the nape, its front edges drawn in under the chin to the knot; both faces.</summary>
        private static void Hood(ShellDecal.Mesh mesh, List<Vector2> uvs, float r, Color32 cloth)
        {
            const int around = 36, down = 18;
            Grid(mesh, uvs, around, down, (a, k) =>
            {
                float s = k / (float)down;
                // (the face's opening: from 70 degrees off the face at the brow to 14 under the chin)
                float edge = Mathf.Lerp(70f, 14f, Smooth(0.4f, 1f, s)) * Mathf.Deg2Rad;
                float th = Mathf.Lerp(edge, 2 * Mathf.PI - edge, a / (float)around);
                float front = Mathf.Max(0, Mathf.Cos(th));
                float yTop = Brow(r, th) + 0.12f * r, yBottom = Mathf.Lerp(-1.5f * r, -1.24f * r, front);
                float y = Mathf.Lerp(yTop, yBottom, s);
                // close round the head above, hanging out behind and drawn in to the jaw in front below; a soft fold or two down it
                float low = Smooth(0.25f, 1f, s);
                float rx = Mathf.Lerp(1.07f * r, Mathf.Lerp(1.32f * r, 0.86f * r, front), low);
                float rz = Mathf.Lerp(1.0f * r, Mathf.Lerp(1.16f * r, 0.8f * r, front), low);
                float fold = 1 + 0.05f * Mathf.Sin(th * 6 + s * 2) * low;
                return new Vector3(Mathf.Cos(th) * rx * fold, y, Mathf.Sin(th) * rz * fold);
            }, (a, k) => new Vector2(a / (float)around * 4.6f * r / Tile, -k / (float)down * 1.6f * r / Tile),
            (a, k) => Shade(cloth, 0.92f), v => new Vector3(v.x, 0, v.z), true);
        }

        /// <summary>The knot under the chin: a lumpy ball of the cloth's ends.</summary>
        private static void Knot(ShellDecal.Mesh mesh, List<Vector2> uvs, float r, Color32 cloth)
        {
            var at = new Vector3(0.86f * r, -1.3f * r, 0);
            var radii = new Vector3(0.2f, 0.17f, 0.26f) * r;
            const int around = 14, up = 9;
            Grid(mesh, uvs, around, up, (a, k) =>
            {
                float th = 2 * Mathf.PI * a / around, ph = Mathf.PI * (1 - k / (float)up);
                float lump = 1 + 0.12f * Mathf.Sin(th * 3 + ph * 2);
                return at + Vector3.Scale(new Vector3(Mathf.Cos(th) * Mathf.Sin(ph), -Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph)), radii) * lump;
            }, (a, k) => new Vector2(a / (float)around * 1.4f * r / Tile, k / (float)up * 0.6f * r / Tile), (a, k) => Shade(cloth, 0.9f), v => v - at, false);
        }

        /// <summary>One of the two ends from the knot down the chest to about mid-sternum: a strip widening and twisting a little, its end cut to a point; both faces.</summary>
        private static void Tail(ShellDecal.Mesh mesh, List<Vector2> uvs, float r, Color32 cloth, int side)
        {
            const int across = 5, down = 16;
            float length = 2.3f * r;
            Grid(mesh, uvs, across, down, (a, k) =>
            {
                float s = k / (float)down, w = a / (float)across - 0.5f;
                float width = Mathf.Lerp(0.26f, 0.42f, s) * r;
                // (the end cut aslant: the outer corner hangs lower)
                float y = -1.36f * r - length * s - (s > 0.85f ? (w * side + 0.5f) * 0.25f * r * (s - 0.85f) / 0.15f : 0);
                float x = Mathf.Lerp(1.0f, 1.42f, Mathf.Sqrt(s)) * r + 0.03f * r * Mathf.Sin(s * 7 + side);
                float z = side * (0.07f + 0.08f * s) * r + w * width * Mathf.Cos(0.35f * Mathf.Sin(s * 4 + side));
                return new Vector3(x + w * width * 0.25f * Mathf.Sin(s * 4 + side) * side, y, z);
            }, (a, k) => new Vector2(a / (float)across * 0.35f * r / Tile, -k / (float)down * length / Tile),
            (a, k) => Shade(cloth, 0.95f), v => Vector3.right, true);
        }

        // ---- a grid of points as triangles -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// A (cols + 1) x (rows + 1) grid of points (<paramref name="at"/>), its normals from its neighbours turned to face <paramref name="outward"/> of a point,
        /// laid as triangles; with <paramref name="twoSided"/> its points again with the normals turned in, for the inside of a hanging cloth.
        /// </summary>
        private static void Grid(ShellDecal.Mesh mesh, List<Vector2> uvs, int cols, int rows, Func<int, int, Vector3> at, Func<int, int, Vector2> uvAt,
            Func<int, int, Color32> colour, Func<Vector3, Vector3> outward, bool twoSided)
        {
            var points = new Vector3[cols + 1, rows + 1];
            for (int a = 0; a <= cols; a++)
                for (int k = 0; k <= rows; k++) points[a, k] = at(a, k);
            foreach (float face in twoSided ? new[] { 1f, -1f } : new[] { 1f })
            {
                int first = mesh.Count;
                for (int a = 0; a <= cols; a++)
                    for (int k = 0; k <= rows; k++)
                    {
                        Vector3 du = points[Math.Min(cols, a + 1), k] - points[Math.Max(0, a - 1), k];
                        Vector3 dv = points[a, Math.Min(rows, k + 1)] - points[a, Math.Max(0, k - 1)];
                        Vector3 n = Vector3.Cross(du, dv);
                        if (n.sqrMagnitude < 1e-14f) n = outward(points[a, k]);
                        n.Normalize();
                        if (Vector3.Dot(n, outward(points[a, k])) < 0) n = -n;
                        mesh.Add(points[a, k], n * face, colour(a, k), Rough, Metal);
                        uvs.Add(uvAt(a, k));
                    }
                for (int a = 0; a < cols; a++)
                    for (int k = 0; k < rows; k++)
                    {
                        int i00 = first + a * (rows + 1) + k, i10 = i00 + rows + 1, i01 = i00 + 1, i11 = i10 + 1;
                        Vector3 n = (mesh.Normals[i00] + mesh.Normals[i11]).normalized;
                        mesh.Tri(i00, i10, i11, n);
                        mesh.Tri(i00, i11, i01, n);
                    }
            }
        }

        private static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3 - 2 * t);
        }

        private static Color32 Shade(Color32 c, float k) => new Color32((byte)Mathf.Clamp(c.r * k, 0, 255), (byte)Mathf.Clamp(c.g * k, 0, 255), (byte)Mathf.Clamp(c.b * k, 0, 255), 0);

        private static Color32 Hex(string hex, Color32 or)
        {
            if (hex == null || hex.Length != 7 || hex[0] != '#') return or;
            try { int v = Convert.ToInt32(hex.Substring(1), 16); return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 0); }
            catch (FormatException) { return or; }
        }

        // ---- the weave -----------------------------------------------------------------------------------------------------------------------------

        private static Texture2D _weave;

        /// <summary>
        /// The cotton's normal map (linear, mip-mapped, tiling): a plain weave of 18 threads a tile each way, each thread over one and under the next, over a
        /// soft crumple of wrinkles (a tiling value noise of 4 and 8 cells) and a few creases along the wrap. Made once, on the main thread.
        /// </summary>
        public static Texture2D WeaveNormal()
        {
            if (_weave != null) return _weave;
            const int size = 256, threads = 18;
            var height = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float a = u * threads, b = v * threads;
                    int i = (int)Mathf.Floor(a), j = (int)Mathf.Floor(b);
                    float fa = a - i, fb = b - j;
                    bool warpOver = ((i + j) & 1) == 0;
                    float warp = Mathf.Sin(Mathf.PI * fb) * (warpOver ? 1f : 0.45f) * (0.75f + 0.25f * Mathf.Sin(Mathf.PI * fa));
                    float weft = Mathf.Sin(Mathf.PI * fa) * (warpOver ? 0.45f : 1f) * (0.75f + 0.25f * Mathf.Sin(Mathf.PI * fb));
                    float weave = Mathf.Max(warp, weft);
                    float crumple = Noise(u, v, 4, 11) * 0.6f + Noise(u, v, 8, 29) * 0.4f;
                    float crease = Mathf.Pow(Mathf.Abs(Mathf.Sin(2 * Mathf.PI * (v * 3 + 0.15f * Noise(u, v, 2, 5)))), 6f);
                    height[y * size + x] = weave * 0.35f + crumple * 6f - crease * 1.5f;
                }
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = height[y * size + (x + 1) % size] - height[y * size + (x + size - 1) % size];
                    float dy = height[((y + 1) % size) * size + x] - height[((y + size - 1) % size) * size + x];
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * size + x] = new Color32((byte)Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255), (byte)Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255), (byte)Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255), 255);
                }
            _weave = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "head wrap cotton weave", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            _weave.SetPixels32(pixels);
            _weave.Apply(true, true);
            return _weave;
        }

        /// <summary>A tiling value noise of <paramref name="cells"/> cells a tile, 0..1.</summary>
        private static float Noise(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int x0 = (int)Mathf.Floor(x), y0 = (int)Mathf.Floor(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float H(int i, int j)
            {
                i = ((i % cells) + cells) % cells; j = ((j % cells) + cells) % cells;
                uint h = (uint)(i * 374761393 + j * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), fx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), fx), fy);
        }
    }
}
