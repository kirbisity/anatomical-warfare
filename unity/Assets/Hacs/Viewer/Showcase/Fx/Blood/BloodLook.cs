using System;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Blood
{
    /// <summary>
    /// What blood looks like, as the page's shaders say it (bloodview.js BLOOD_GLSL, the stain and pool materials; markview.js MARK_FRAGMENT),
    /// worked per texel into the maps the URP decals draw with (BloodDecal.shadergraph: Base Map colour and alpha, Mask Map R metallic, G
    /// occlusion, B smoothness, A how much of them). Smoothness is 1 - the page's roughness, so wet blood is glossy and dries matt; its colour
    /// browns from the wet arterial red to the dried crust over the page's own seconds.
    /// </summary>
    public static class BloodLook
    {
        public const int Cell = 64, DryLevels = 4;

        /// <summary>A place's ground under blood (the director sets them for the place shown): the tone's gain where it has sunk in, and how far it browns there.</summary>
        public static float SoakShade = 1f, SoakBrown = 0f;
        /// <summary>(wet-and-water lane, off until the owner has seen it) Blood as a wet stain, on a man and in pools and stains on the ground (fresh blood a dark red, not a bright one); on a man a darker red that soaks in with a hard, darker rim and creeps down, brown and matt when dry, bruises fainter, thinned by rain. Read when the marks are baked at a fight's opening (-hacsKnob Blood.BloodLook.WetStain=true).</summary>
        public static bool WetStain = false;
        /// <summary>bloodTone (linear).</summary>
        public static Color Tone(double soak, double wet, double deep)
        {
            double lr = Mix(0.16, 0.42, wet), lg = Mix(0.014, 0.01, wet), lb = Mix(0.014, 0.02, wet);
            double sr = Mix(0.2, 0.34, wet), sg = Mix(0.024, 0.012, wet), sb = Mix(0.02, 0.02, wet);
            double k = Mix(1.0, 0.5, deep);
            double r = Mix(lr, sr, soak) * k, g = Mix(lg, sg, soak) * k, b = Mix(lb, sb, soak) * k;
            // (the wet stain, off by default: blood lying wet is dark because the light goes into it and does not come out: an eighth as bright as the page's 0.42, which
            // glowed pink on wet stone under a bright sky, and darker than a wet flagstone. What shines on it is the sky, in the sky's colour: see Rough)
            // (and dried it is a dark brown, no brighter than it was wet: left at the page's dry red, the drying rim of a pool and of every drop stood round its dark middle
            // as a bright red ring, an outline drawn round a hole)
            if (WetStain) { r *= Mix(0.20, 0.13, wet); g *= Mix(0.50, 0.104, wet); b *= Mix(0.30, 0.078, wet); }
            // (a place's own ground under blood, whichever way the sim holds it (the arena's sand is a hard floor to it): darker as the ground drinks it, browner as it dries;
            // 1 and 0 leave the page's tone)
            double shade = SoakShade, brown = SoakBrown * (1 - 0.6 * wet);
            r *= shade; g *= shade; b *= shade;
            return new Color((float)Mix(r, r * 0.62, brown), (float)Mix(g, r * 0.2, brown), (float)Mix(b, r * 0.09, brown));
        }

        /// <summary>bloodRough.</summary>
        public static double Rough(double soak, double wet, double deep)
        {
            double rough = Mix(Mix(0.5, 0.1, wet), Mix(1.0, Mix(0.9, 0.16, deep), wet), soak);
            // (the wet stain: a smoother face while it is wet, so the light on it is a narrow glint and not a pale sheet; uncoloured, as the maps hold no metal)
            return WetStain ? rough * Mix(1.0, 0.45, wet) : rough;
        }

        public static double Mix(double a, double b, double t) => a + (b - a) * t;
        public static double Smooth(double e0, double e1, double x) { double t = Math.Clamp((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t); }
        private static double Fract(double x) => x - Math.Floor(x);

        /// <summary>bloodHash and bloodValue (the pool's ragged edge).</summary>
        public static double Hash(double x, double y) => Fract(Math.Sin(x * 127.1 + y * 311.7) * 43758.5453);
        public static double Value(double x, double y)
        {
            double ix = Math.Floor(x), iy = Math.Floor(y), fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mix(Mix(Hash(ix, iy), Hash(ix + 1, iy), fx), Mix(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx), fy);
        }

        private static double Noise(double x, double y) { double s = Math.Sin(x * 127.1 + y * 311.7) * 43758.5453; return s - Math.Floor(s); }

        /// <summary>
        /// How far a round drop's edge lies out along a way from its middle, over its radius: a little oval, a little out of true, no corner anywhere. (The page's was three sines of the
        /// angle, 3, 7 and 13 to the turn: a maple leaf; a noise read round it, 12-23, came out in corners, as pebbles.)
        /// </summary>
        public static double DropEdge(int cell, double angle) =>
            1 + 0.045 * Math.Sin(2 * angle + 2 * Math.PI * Noise(cell, 40)) + 0.018 * Math.Sin(3 * angle + 2 * Math.PI * Noise(cell, 41));

        /// <summary>
        /// bloodSplatAtlas: the 4 x 4 splat shapes, alpha 0..1: the even cells a round drop (<see cref="DropEdge"/>), the odd a drop that came slantwise, its round head behind and its
        /// tail drawn thin along +u; a few specks beside each.
        /// </summary>
        public static float[] SplatAlpha()
        {
            const int cells = 4, size = Cell, width = cells * size;
            var alpha = new float[width * width];
            for (int cell = 0; cell < cells * cells; cell++)
            {
                int cx = cell % cells, cy = cell / cells;
                bool tail = cell % 2 == 1;
                int n = 3 + cell % 4;
                var sat = new double[n * 3];
                for (int k = 0; k < n; k++)
                {
                    double angle = Noise(cell, k) * Math.PI * 2, reach = 0.62 + 0.25 * Noise(cell + 9, k);
                    sat[k * 3] = Math.Cos(angle) * reach; sat[k * 3 + 1] = Math.Sin(angle) * reach * (tail ? 0.45 : 1); sat[k * 3 + 2] = 0.018 + 0.04 * Noise(cell + 17, k);
                }
                double radius = (tail ? 0.24 : 0.42) + 0.05 * Noise(cell, 31);
                const double head = -0.52, end = 0.93;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        double u = (x + 0.5) / size * 2 - 1, v = (y + 0.5) / size * 2 - 1, inside;
                        if (tail)
                        {
                            double along = (u - head) / 1.25;
                            inside = radius - Math.Sqrt(along * along + v * v);
                            if (u > head && u < end) inside = Math.Max(inside, radius * 0.98 * Math.Pow(1 - (u - head) / (end - head), 1.7) - Math.Abs(v));
                        }
                        else inside = radius * DropEdge(cell, Math.Atan2(v, u)) - Math.Sqrt(u * u + v * v);
                        for (int k = 0; k < n; k++) inside = Math.Max(inside, sat[k * 3 + 2] - Math.Sqrt((u - sat[k * 3]) * (u - sat[k * 3]) + (v - sat[k * 3 + 1]) * (v - sat[k * 3 + 1])));
                        alpha[(cy * size + y) * width + cx * size + x] = (float)Math.Clamp(inside / 0.05, 0, 1);
                    }
            }
            return alpha;
        }

        /// <summary>A level of drying (0 wet .. DryLevels-1 dry) as the share still wet.</summary>
        public static double WetOf(int level) => 1 - (double)level / (DryLevels - 1);

        /// <summary>The nearest level for a share still wet.</summary>
        public static int LevelOf(double wet) => Math.Clamp((int)Math.Round((1 - wet) * (DryLevels - 1)), 0, DryLevels - 1);

        public static Texture2D NewMap(int w, int h, bool linear, string name) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false, linear) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };

        /// <summary>
        /// The stains' atlas for one ground (<paramref name="soak"/> 1 sinks in, 0 lies on it): 4 columns of splats and 4 x <see cref="DryLevels"/>
        /// rows (row = level * 4 + the splat's row). The stain material's colour and roughness at each level of drying (vStain), its alpha the
        /// splat's, the edge a little broken by a fine grain.
        /// </summary>
        public static void StainAtlas(float[] splat, int soak, Texture2D baseMap, Texture2D maskMap)
        {
            int w = Cell * 4, rows = 4 * DryLevels;
            var colour = new Color32[w * Cell * rows];
            var mask = new Color32[colour.Length];
            for (int level = 0; level < DryLevels; level++)
            {
                double wet = WetOf(level);
                Color tone = Tone(soak, wet, 0).gamma;
                byte smooth = (byte)Math.Round(255 * (1 - Rough(soak, wet, 0)) * (1 - 0.8 * SoakBrown));
                for (int y = 0; y < Cell * 4; y++)
                    for (int x = 0; x < w; x++)
                    {
                        double a = splat[y * w + x];
                        // (break up perfection: a grain in the blot, darker and thinner where it soaks the ground's grain)
                        double grain = Value(x * 0.37 + level * 17, y * 0.37);
                        a *= soak != 0 ? 0.78 + 0.22 * grain : 0.92 + 0.08 * grain;
                        int at = (level * Cell * 4 + y) * w + x;
                        float shade = (float)(0.9 + 0.1 * grain);
                        // (a browning ground: the blot's thin edge has dried brown and fades into the ground)
                        float thin = SoakBrown * (float)(1 - Smooth(0.25, 0.85, a));
                        if (thin > 0f) a *= 1 - 0.35 * thin;
                        colour[at] = new Color(Mathf.Lerp(tone.r, tone.r * 0.7f, thin) * shade, Mathf.Lerp(tone.g, tone.r * 0.34f, thin) * shade, Mathf.Lerp(tone.b, tone.r * 0.2f, thin) * shade, (float)a);
                        mask[at] = new Color32(0, 255, smooth, (byte)Math.Round(255 * a));
                    }
            }
            baseMap.SetPixels32(colour);
            baseMap.Apply(false, false);
            maskMap.SetPixels32(mask);
            maskMap.Apply(false, false);
        }

        /// <summary>
        /// One pool's maps (the pool material's fragment, per texel): its ragged edge at two sizes, the deep wet middle, a hard floor's darker
        /// rim, the soaked edge thinning into the ground. <paramref name="half"/>: the half width (m) the maps cover round its middle; JS axes.
        /// </summary>
        // (lane 5, round 3: the per-texel angle, spoke and unit distance of a map of `size`, the same for every pool, made once; and the value noise's lattice
        // hashes over the pool's span, made once a painting: the texels' sums are the same numbers as before, without an atan2, a sqrt, a cos, a sin and
        // eight sines a texel)
        private sealed class Grid
        {
            public int Size;
            public double[] Unit, Cos, Sin, Frac;
            public int[] S0, S1;
        }

        [ThreadStatic] private static Grid _grid;
        [ThreadStatic] private static double[] _lattice;

        private static Grid GridOf(int size)
        {
            if (_grid != null && _grid.Size == size) return _grid;
            var g = new Grid { Size = size, Unit = new double[size * size], Cos = new double[size * size], Sin = new double[size * size], Frac = new double[size * size], S0 = new int[size * size], S1 = new int[size * size] };
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    int at = j * size + i;
                    double ux = ((i + 0.5) / size - 0.5) * 2, uz = SimDrawn.Z((j + 0.5) / size - 0.5) * 2;
                    g.Unit[at] = Math.Sqrt(ux * ux + uz * uz);
                    double angle = Math.Atan2(uz, ux);
                    if (angle < 0) angle += Math.PI * 2;
                    double sp = angle / (Math.PI * 2) * BloodSim.Spokes;
                    int s0 = (int)Math.Floor(sp) % BloodSim.Spokes;
                    g.S0[at] = s0; g.S1[at] = (s0 + 1) % BloodSim.Spokes; g.Frac[at] = sp - Math.Floor(sp);
                    g.Cos[at] = Math.Cos(angle); g.Sin[at] = Math.Sin(angle);
                }
            return _grid = g;
        }

        /// <summary>A value noise read through a lattice of hashes cached over [x0, x1] x [y0, y1] (the same numbers as <see cref="Value"/>).</summary>
        private struct Lattice
        {
            public double X0, Y0; public int W, H, Offset;
            public static Lattice Make(double x0, double x1, double y0, double y1, ref double[] store, int offset, int most, out int used)
            {
                var l = new Lattice { X0 = Math.Floor(x0), Y0 = Math.Floor(y0), Offset = offset };
                l.W = (int)(Math.Floor(x1) - l.X0) + 2; l.H = (int)(Math.Floor(y1) - l.Y0) + 2;
                used = l.W * l.H;
                // (a lattice with more points than the texels would read four times: not worth making; every read hashes as before)
                if (used > most) { l.W = l.H = 0; used = 0; return l; }
                if (store == null || store.Length < offset + used) Array.Resize(ref store, Math.Max(offset + used, store == null ? 0 : store.Length * 2));
                for (int b = 0; b < l.H; b++)
                    for (int a = 0; a < l.W; a++) store[offset + b * l.W + a] = Hash(l.X0 + a, l.Y0 + b);
                return l;
            }

            public double Value(double[] store, double x, double y)
            {
                double ix = Math.Floor(x), iy = Math.Floor(y), fx = x - ix, fy = y - iy;
                int a = (int)(ix - X0), b = (int)(iy - Y0);
                if (a < 0 || b < 0 || a + 1 >= W || b + 1 >= H) return BloodLook.Value(x, y);
                int at = Offset + b * W + a;
                fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                return Mix(Mix(store[at], store[at + 1], fx), Mix(store[at + W], store[at + W + 1], fx), fy);
            }
        }

        public static void PoolMaps(BloodSim.Pool pool, double clock, double half, double slopeX, double slopeZ, Color32[] colour, Color32[] mask, int size)
        {
            double soak = pool.Soak, wetFed = 1 - Smooth(5, 30, clock - pool.FedAt), seed = pool.Seed;
            Grid g = GridOf(size);
            // (a drip is round and a wide pool runs out in lobes: the smaller, the less of its unevenness is drawn. 12-23: every drip had a pool's lobes, and read as a pebble)
            double lobes = 0.2 + 0.8 * Smooth(0.07, 0.4, pool.Radius);
            double x0 = pool.X - half, x1 = pool.X + half, z0 = pool.Z - half, z1 = pool.Z + half;
            Lattice broadL = Lattice.Make(x0 * 7 + seed, x1 * 7 + seed, z0 * 7 + seed, z1 * 7 + seed, ref _lattice, 0, 2 * size * size, out int usedB);
            Lattice fineL = Lattice.Make(x0 * 46 + seed * 3, x1 * 46 + seed * 3, z0 * 46 + seed * 3, z1 * 46 + seed * 3, ref _lattice, usedB, 2 * size * size, out _);
            double[] store = _lattice;
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    int at = j * size + i;
                    double dist = g.Unit[at] * half;
                    double weight = 1 + (Mix(pool.Weights[g.S0[at]], pool.Weights[g.S1[at]], g.Frac[at]) - 1) * lobes;
                    double reach = pool.Radius * weight * (1 + 2.5 * (g.Cos[at] * slopeX + g.Sin[at] * slopeZ));
                    double r = reach > 1e-6 ? dist / reach : 2;
                    if (r > 1.0) { colour[at] = default; mask[at] = default; continue; }
                    double dx = ((i + 0.5) / size - 0.5) * 2 * half, dz = SimDrawn.Z((j + 0.5) / size - 0.5) * 2 * half;
                    double px = pool.X + dx, pz = pool.Z + dz;
                    double broad = broadL.Value(store, px * 7 + seed, pz * 7 + seed), fine = fineL.Value(store, px * 46 + seed * 3, pz * 46 + seed * 3);
                    double edge = 0.86 + 0.13 * broad - 0.07 * fine * soak;
                    double inside = 1 - Smooth(edge - Mix(0.015, 0.09, soak), edge, r);
                    double core = 1 - Smooth(0.35 + 0.25 * broad, 0.72 + 0.2 * broad, r);
                    double wet = Mix(1, wetFed * core, soak);
                    double rim = (1 - soak) * Smooth(edge - 0.08, edge - 0.02, r);
                    Color tone = Tone(soak, wet, Math.Max(core * 0.8, rim * 0.5)).gamma;
                    double alpha = inside * Mix(0.97, Mix(0.86, 0.97, core) - 0.3 * (fine >= 0.8 ? 1 : 0) * (1 - core) * Smooth(edge - 0.3, edge, r), soak);
                    alpha = Math.Clamp(alpha, 0, 1);
                    colour[at] = new Color(tone.r, tone.g, tone.b, (float)alpha);
                    byte smooth = (byte)Math.Round(255 * Math.Clamp(1 - Rough(soak, wet, core), 0, 1) * (1 - 0.8 * SoakBrown));
                    mask[at] = new Color32(0, 255, smooth, (byte)Math.Round(255 * alpha));
                }
        }

        /// <summary>
        /// The marks' atlas (markview.js MARK_FRAGMENT on a patch of skin or cloth, as a decal can only lay it over what is there): columns by
        /// kind (wound, blunt, score, spatter), rows by drying (or coming up). The gash along +u, its gape, blood soaked round it.
        /// </summary>
        public static void MarkAtlas(Texture2D baseMap, Texture2D maskMap)
        {
            int w = Cell * 4, h = Cell * DryLevels;
            var colour = new Color32[w * h];
            var mask = new Color32[w * h];
            for (int level = 0; level < DryLevels; level++)
            {
                double dry = 1 - WetOf(level);
                for (int kind = 0; kind < 4; kind++)
                    for (int y = 0; y < Cell; y++)
                        for (int x = 0; x < Cell; x++)
                        {
                            double u = (x + 0.5) / Cell * 2 - 1, v = (y + 0.5) / Cell * 2 - 1;
                            double n = Value(x * 0.21 + kind * 7, y * 0.21 + level * 3), fine = Value(x * 0.9 + 31, y * 0.9 + kind);
                            Color c;
                            double a, rough;
                            Color red = WetStain ? Color.Lerp(new Color(0.20f, 0.008f, 0.010f), new Color(0.060f, 0.020f, 0.012f), (float)dry)
                                : Color.Lerp(new Color(0.36f, 0.012f, 0.02f), new Color(0.12f, 0.016f, 0.012f), (float)dry);
                            if (kind == 0)
                            {
                                // the gash (half its box along u is the cut, the rest its blood); taper to the ends
                                double t = Math.Clamp(Math.Abs(u) / 0.55, 0, 1);
                                double taper = Math.Sqrt(Math.Max(0, 1 - t * t));
                                double gape = 0.09 * taper;
                                double d = Math.Abs(v);
                                double core = Math.Abs(u) < 0.55 ? 1 - Smooth(gape * 0.55, gape, d) : 0;
                                double soakR = 0.75 * (0.65 + 0.7 * n);
                                double blood = (1 - Smooth(soakR * 0.55, soakR, Math.Sqrt(u * u * 0.55 + v * v * 1.6))) * (0.8 + 0.2 * fine);
                                c = Color.Lerp(red, new Color(0.13f, 0.004f, 0.008f), (float)core);
                                a = Math.Max(blood * 0.9, core);
                                rough = Mix(0.22, 0.75, dry);
                                if (WetStain)
                                {
                                    // the cloth drinks it: a ragged patch with a hard edge, thinner and darker toward its rim where the wicking front leaves its ring, drawn out down the box's -v side
                                    soakR = 0.62 * (0.65 + 0.7 * n);
                                    double away = Math.Sqrt(u * u * 0.55 + v * v * (v < 0 ? 1.0 : 1.6)) / soakR;
                                    double rim = Smooth(0.62, 0.92, away);
                                    c = Color.Lerp(red, new Color(0.07f, 0.003f, 0.005f), (float)Math.Max(core, 0.55 * rim));
                                    a = Math.Max((1 - Smooth(0.90, 1.0, away)) * Mix(0.88, 0.70, rim) * (0.9 + 0.1 * fine), core);
                                    rough = Mix(0.20, 0.88, dry);
                                }
                            }
                            else if (kind == 1)
                            {
                                double r = Math.Sqrt(u * u + v * v);
                                double round = 1 - Smooth(0.25, 0.8 + 0.4 * n, r);
                                c = Color.Lerp(new Color(0.42f, 0.13f, 0.14f), new Color(0.2f, 0.08f, 0.17f), (float)dry);
                                a = round * 0.45 * (0.65 + 0.35 * fine);
                                rough = 0.7;
                                if (WetStain)
                                {
                                    // (a bruise coming up is under the skin, so faint)
                                    c = Color.Lerp(new Color(0.22f, 0.05f, 0.06f), new Color(0.10f, 0.045f, 0.09f), (float)dry);
                                    a = round * 0.24 * (0.65 + 0.35 * fine);
                                }
                            }
                            else if (kind == 2)
                            {
                                double t = Math.Clamp(Math.Abs(u) / 0.9, 0, 1);
                                double line = (1 - Smooth(0.02, 0.05, Math.Abs(v))) * (t < 1 ? 1 : 0) * Math.Sqrt(1 - t * t);
                                c = new Color(0.08f, 0.06f, 0.05f);
                                a = line * 0.75;
                                rough = 0.6;
                            }
                            else
                            {
                                double r = Math.Sqrt(u * u + v * v);
                                double spot = 1 - Smooth(0.2, 1, r);
                                double drops = (0.6 * fine + 0.4 * n >= 1 - 0.55 * spot ? 1 : 0) * (spot > 0.02 ? 1 : 0);
                                c = red;
                                a = drops * 0.9;
                                rough = WetStain ? Mix(0.20, 0.85, dry) : Mix(0.25, 0.7, dry);
                            }
                            int at = (level * Cell + y) * w + kind * Cell + x;
                            Color g = c.gamma;
                            colour[at] = new Color(g.r, g.g, g.b, (float)Math.Clamp(a, 0, 1));
                            mask[at] = new Color32(0, 255, (byte)Math.Round(255 * (1 - rough)), (byte)Math.Round(255 * Math.Clamp(a, 0, 1)));
                        }
            }
            baseMap.SetPixels32(colour);
            baseMap.Apply(false, false);
            maskMap.SetPixels32(mask);
            maskMap.Apply(false, false);
        }
    }
}
