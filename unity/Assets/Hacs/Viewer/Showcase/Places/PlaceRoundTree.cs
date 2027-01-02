using System;
using System.Collections.Generic;
using Hacs.Viewer.Env.Plants;
using Hacs.Viewer.Land;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (next18) A round-crowned tree (the page's broadleaf, camphor, banyan: ENV_TREES shape 'round') built as the page builds its crowns (env/trees.js, PlantBuild's port):
    /// the kind's masses of foliage on spreading limbs (PlantBuild.CrownMasses), leaf cards on the outside of each mass from the page's own leaf atlas (CrownPoint), each card
    /// lit by the way the whole crown's surface faces there (half its mass's roundness, half the crown's: the crown shades as one) and darker inside and beneath (the
    /// page's open = mix(1 - inner, 1, depth^2) x (0.72 + 0.28 n.y), in the vertex colour), over a dark solid core per mass so the crown reads dense, not see-through.
    /// The trunk and the limbs that carry the masses under it. Poly Haven's island tree it replaces read thin, wispy and grey beside the page's round dark crowns.
    /// (live4) The cards carry sprays of Poly Haven's scanned leaves (PlaceLeafSpray), 800 a near tree, and the cores are off: the smooth core balls between the page's
    /// drawn sprigs read as clip-art blobs at close range; the leaves' tints a little lighter and warmer (the reference's mid green crowns).
    /// Submeshes: 0 bark, 1 the cores (empty when off), 2 the cards; all on Hacs/Showcase/Forest with its vertex shade on.
    /// </summary>
    internal static class PlaceRoundTree
    {
        /// <summary>Leaf cards a near tree (the page's near band: 340); a far one's share of them.</summary>
        public static int Cards = 800;
        public static float FarCards = 0.4f;
        /// <summary>The cards' size times the kind's (ENV_TREES card: a share of the height).</summary>
        public static float CardSize = 1f;
        /// <summary>Each mass's core: its radius's share of the mass's, and the core's shade beside the cards' (darker: the crown's inside seen between the leaves).</summary>
        public static float CoreRadius = 0f, CoreShade = 0.72f;
        /// <summary>The variants built of each kind.</summary>
        public static int Variants = 3;
        /// <summary>The wrap of the sun round the crown (Forest's _Wrap: the page's facing = n.l x 0.7 + 0.3).</summary>
        public static float Wrap = 1f;
        /// <summary>(live3) The bark's tint's gain over the kind's bark colour, and the leaves' light let through times the look's (the crowns' lit edges toward a low sun).</summary>
        public static float BarkGain = 4f, Through = 1.6f;   // (final: 1.6, was 2: under the storm break's hard sun the crowns glowed lime)
        /// <summary>(live7) The trunk's foot: its flare's widening over the trunk's radius and how tall (m) it runs, the buttress roots and how far out (times the trunk's
        /// radius) they reach; the bark's shade at the ground and the height (m) it is whole by; the bark's age (moss and damp low down).</summary>
        public static float Flare = 1.6f, FlareTall = 0.9f, RootReach = 4f, FootShade = 0.5f, FootRise = 1.6f, BarkAge = 0.8f;
        public static int Roots = 5;

        /// <summary>(live4) The leaves' tints times <see cref="LeafGain"/>, their red times <see cref="LeafWarm"/> and blue over it (the crowns' mid green, yellow-green in the sun, as the reference's).</summary>
        public static float LeafGain = 1.1f, LeafWarm = 1.1f;   // (final: 1.1, was 1.22: the near crowns brighter than the grass under them)
        /// <summary>(live4) A bush's leaves times this over a crown's; how far apart the two tints each plant picks between are.</summary>
        public static float BushGain = 0.9f, TintSpread = 0.25f;   // (final: 0.9, was 1.15: pale lime balls at the trees' feet)

        private static Texture2D _atlas;
        /// <summary>(live4) The cards from the scanned leaves' sprays (PlaceLeafSpray), not the page's drawn atlas.</summary>
        public static bool Sprays = true;
        private static bool _sprays;

        // (the meadow's variants: a kind's leaves left on it (a share of Cards) and the bare twigs a mass that show for the fallen ones: PlaceAutumn.Thinned, by the
        // kind's name (a bush's and a sapling's are their kind's); a kind not named keeps every leaf and shows no twig)
        private static (float Leaves, int Twigs) ThinOf(TreeKind kind)
        {
            string name = kind.Name ?? "";
            foreach (string suffix in new[] { " bush", " young" }) if (name.EndsWith(suffix, StringComparison.Ordinal)) name = name.Substring(0, name.Length - suffix.Length);
            return PlaceAutumn.Thinned.TryGetValue(name, out (float Leaves, int Twigs) thin) ? thin : (1f, 0);
        }

        /// <param name="variants">How many are built (0: <see cref="Variants"/>).</param>
        /// <param name="seed">Added to each one's seed: a kind's own shapes (0: the shapes every kind shares).</param>
        public static PlacePlants.Model[] Models(TreeKind kind, bool far, Shader shader, ForestLook look, Color leaf, Color leaf2, Color bark, List<UnityEngine.Object> owned, int variants = 0, int seed = 0)
        {
            if (_atlas == null || _sprays != Sprays)
            {
                Texture2D sprays = Sprays ? PlaceLeafSpray.Atlas() : null;
                _sprays = sprays != null;
                _atlas = sprays != null ? sprays : PlantField.LeafAtlas(out _);
            }
            var bark_ = new Material(shader) { name = "round_trunk", hideFlags = HideFlags.DontSave, enableInstancing = true };
            bark_.SetFloat("_NearFade", 1f);
            if (ShowcaseForest.Load?.Invoke(ShowcaseForest.Root + "island_tree_01/island_tree_01_trunk_diff_1k.jpg", typeof(Texture)) is Texture t) bark_.SetTexture("_BaseMap", t);
            if (ShowcaseForest.Load?.Invoke(ShowcaseForest.Root + "island_tree_01/island_tree_01_trunk_nor_gl_1k.png", typeof(Texture)) is Texture n) bark_.SetTexture("_NormalMap", n);
            // (live3: the bark's tint times BarkGain over the dark trunk scan: at 2.2 the trunks drew black against the light)
            Color barkTint = new Color(Mathf.Min(2.5f, bark.r * BarkGain), Mathf.Min(2.5f, bark.g * BarkGain), Mathf.Min(2.5f, bark.b * BarkGain), 1f);
            bark_.SetColor("_Tint", barkTint); bark_.SetColor("_Tint2", barkTint * 0.85f);
            bark_.SetFloat("_Rough", look.BarkRough);
            bark_.SetFloat("_Cull", 0f);
            bark_.SetFloat("_VertexShade", 1f);
            bark_.SetFloat("_Age", BarkAge);
            bark_.SetColor("_AgeTint", new Color(0.78f, 0.76f, 0.7f, 1f));
            bark_.SetColor("_MossTint", new Color(0.62f, 0.72f, 0.4f, 1f));
            bark_.SetVector("_Wind", new Vector4(look.CrownSway, 0, 14f, 0));
            var core = new Material(shader) { name = "round_core", hideFlags = HideFlags.DontSave, enableInstancing = true };
            core.SetFloat("_NearFade", 1f);
            var cards = new Material(shader) { name = "round_cards", hideFlags = HideFlags.DontSave, enableInstancing = true };
            cards.SetFloat("_NearFade", 1f);
            // (live4: a bush lighter than a crown (its leaves low in the shade of the grass round it drew it as a dark blob), and the two tints apart, so each plant
            // stands somewhere between a cooler deeper green and a warmer yellow-green (the shader's per-plant pick between them))
            float gain = LeafGain * (kind.Name != null && kind.Name.EndsWith(" bush", StringComparison.Ordinal) ? BushGain : 1f);
            Color Leafy(Color c, float r, float g, float b) => new Color(c.r * gain * LeafWarm * r, c.g * gain * g, c.b * gain / LeafWarm * b, c.a);
            foreach (Material m in new[] { core, cards })
            {
                m.SetColor("_Tint", Leafy(leaf, 1f - TintSpread * 0.5f, 1f - TintSpread * 0.3f, 1f + TintSpread * 0.2f));
                m.SetColor("_Tint2", Leafy(leaf2, 1f + TintSpread * 0.6f, 1f + TintSpread * 0.4f, 1f - TintSpread));
                m.SetFloat("_Foliage", 0f);
                m.SetFloat("_VertexShade", 1f);
                m.SetFloat("_Wrap", Wrap);
                Color through = look.NeedleThrough;
                m.SetColor("_Translucency", new Color(through.r * Through, through.g * Through, through.b * Through, through.a));
                m.SetVector("_Wind", new Vector4(look.CrownSway, m == cards ? look.CrownShake : 0f, 14f, 0));
                m.SetFloat("_Rough", 1f);
                m.SetFloat("_Cull", 0f);
            }
            cards.SetTexture("_BaseMap", _atlas);
            cards.SetFloat("_Cutoff", 0.5f);
            cards.EnableKeyword("_HACS_CUT");
            owned.Add(bark_); owned.Add(core); owned.Add(cards);
            var models = new PlacePlants.Model[Math.Max(1, variants > 0 ? variants : Variants)];
            double height = (kind.HeightLo + kind.HeightHi) / 2;
            for (int v = 0; v < models.Length; v++)
            {
                Mesh mesh = Build(kind, height, 17 + v * 31 + (far ? 1000 : 0) + seed, far);
                owned.Add(mesh);
                models[v] = new PlacePlants.Model { Mesh = mesh, Materials = new[] { bark_, core, cards }, Height = (float)height, Radius = (float)(kind.CrownWide * height * 0.9) };
            }
            return models;
        }

        private sealed class Lists
        {
            public readonly List<Vector3> P = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector4> T = new List<Vector4>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<int>[] Sub = { new List<int>(), new List<int>(), new List<int>() };
            public int Add(Vector3 p, Vector3 n, Vector2 uv, Color c, Vector4 t)
            {
                P.Add(p); N.Add(n); Uv.Add(uv); C.Add(c); T.Add(t);
                return P.Count - 1;
            }
        }

        /// <summary>One tree of <paramref name="kind"/>, <paramref name="height"/> m tall, its foot at the origin.</summary>
        public static Mesh Build(TreeKind kind, double height, int seed, bool far)
        {
            var random = new EnvNoise.Generator(seed);
            var crown = new Crown { Wide = kind.CrownWide, Tall = kind.CrownTall, At = kind.CrownAt, Taper = 0.8 };
            Mass[] masses = PlantBuild.CrownMasses(kind, random, crown);
            float h = (float)height;
            var l = new Lists();
            // the bark: the trunk to the fork, a limb up to each mass
            float trunkR = (float)(kind.Trunk * height);
            float fork = (float)((kind.CrownAt - kind.CrownTall * kind.Fork) * height);
            Tube(l, Vector3.zero, new Vector3(0, Mathf.Max(fork, 0.3f * h) + 0.4f, 0), trunkR, trunkR * 0.7f, far ? 5 : 7, far ? 1 : 3);
            // (live7, the owner: "at bottom of the tree the transition need to be natural": the trunk flares into the ground on buttress roots, sunk a little, not a
            // pole stabbed into the lawn; the bark darker and mossy toward the foot (the bark's vertex shade and age))
            if (trunkR > 0.05f && Flare > 0f)
            {
                Tube(l, new Vector3(0, -0.25f, 0), new Vector3(0, FlareTall, 0), trunkR * (1f + Flare), trunkR * 1.02f, far ? 5 : 8, far ? 1 : 2);
                int roots = far ? 3 : Roots;
                var rootRandom = new EnvNoise.Generator(seed + 7919);
                double turn = rootRandom.Next() * Math.PI * 2;
                for (int k = 0; k < roots; k++)
                {
                    float a = (float)(turn + k * Math.PI * 2 / roots + (rootRandom.Next() - 0.5) * 0.8);
                    float reach = trunkR * RootReach * (0.75f + 0.5f * (float)rootRandom.Next());
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Tube(l, way * (trunkR * 0.5f) + Vector3.up * (FlareTall * 0.7f), way * reach + Vector3.down * 0.12f, trunkR * 0.5f, trunkR * 0.12f, far ? 3 : 5, far ? 1 : 2);
                }
            }
            foreach (Mass m in masses)
            {
                var from = new Vector3((float)m.FromX * h, (float)m.FromY * h, (float)m.FromZ * h);
                var to = new Vector3((float)m.X * h, (float)m.Y * h, (float)m.Z * h);
                Tube(l, from, Vector3.Lerp(from, to, 0.85f), trunkR * 0.55f, trunkR * 0.2f, far ? 4 : 5, 1);
            }
            // (the meadow's variants: where the leaves have fallen the twigs show: thin sticks from each limb out to the crown's edge)
            (float leaves, int twigs) = ThinOf(kind);
            if (twigs > 0)
            {
                var end = new double[7];
                int sticks = masses.Length * (far ? Math.Max(1, twigs / 2) : twigs);
                for (int k = 0; k < sticks; k++)
                {
                    PlantBuild.CrownPoint(kind, random, masses, end);
                    var tip = new Vector3((float)end[0] * h, (float)end[1] * h, (float)end[2] * h);
                    Mass near = masses[0]; float best = float.MaxValue;
                    foreach (Mass m in masses)
                    {
                        float d = (new Vector3((float)m.X * h, (float)m.Y * h, (float)m.Z * h) - tip).sqrMagnitude;
                        if (d < best) { best = d; near = m; }
                    }
                    var root = Vector3.Lerp(new Vector3((float)near.FromX * h, (float)near.FromY * h, (float)near.FromZ * h), new Vector3((float)near.X * h, (float)near.Y * h, (float)near.Z * h), 0.45f + 0.4f * (float)random.Next());
                    Tube(l, root, tip, trunkR * 0.16f, trunkR * 0.03f, 3, 1);
                }
            }
            // the cores: a sphere a mass, flattened as the mass is, shaded as the crown
            // (live4: no cores by default: with the scanned sprays the crown is dense enough, and the cores' smooth balls read as clip-art between the leaves)
            (Vector3[] sphere, int[] faces) = Ico(far ? 1 : 2);
            if (CoreRadius > 0.05f)
            foreach (Mass m in masses)
            {
                var c = new Vector3((float)m.X * h, (float)m.Y * h, (float)m.Z * h);
                float r = (float)m.Radius * h * CoreRadius;
                int first = l.P.Count;
                foreach (Vector3 d in sphere)
                {
                    var p = c + new Vector3(d.x * r, d.y * r * (float)m.Flat, d.z * r);
                    Vector3 n = Facing(kind, d, p / h, out double whole);
                    double depth = Math.Min(1, 0.25 + 0.75 * whole) * (0.55 + 0.45 * CoreRadius);
                    l.Add(p, n, Vector2.zero, Grey(Open(depth, n.y) * CoreShade), Tangent(n));
                }
                foreach (int f in faces) l.Sub[1].Add(first + f);
            }
            // the cards: the page's leaf cards on the outside of the masses
            int count = Mathf.Max(8, Mathf.RoundToInt(Cards * (far ? FarCards : 1f) * leaves));
            var o = new double[7];
            for (int k = 0; k < count; k++)
            {
                PlantBuild.CrownPoint(kind, random, masses, o);
                var at = new Vector3((float)o[0] * h, (float)o[1] * h, (float)o[2] * h);
                var n = new Vector3((float)o[3], (float)o[4], (float)o[5]);
                float size = (float)(kind.Card * height * (0.8 + random.Next() * 0.5)) * CardSize * (far ? 1.35f : 1f);
                // (a card faces out from the crown, turned a random way about that, rolled a random way: never edge-on to the whole view at once)
                var face = (n + new Vector3((float)random.Next() * 2 - 1, (float)random.Next() * 2 - 1, (float)random.Next() * 2 - 1) * 0.9f).normalized;
                Vector3 side = Vector3.Cross(Mathf.Abs(face.y) < 0.95f ? Vector3.up : Vector3.right, face).normalized;
                Vector3 up = Vector3.Cross(face, side);
                float roll = (float)(random.Next() * Math.PI * 2);
                Vector3 a = (side * Mathf.Cos(roll) + up * Mathf.Sin(roll)) * size * 0.5f, b = (-side * Mathf.Sin(roll) + up * Mathf.Cos(roll)) * size * 0.5f;
                // (the atlas's dense round sprays (tiles 0 and 1, as the page picks a broadleaf's), and the twig spray at the rim)
                int grid = _sprays ? PlaceLeafSpray.Grid : PlantTables.Atlas;
                int tile = _sprays ? (int)Math.Floor(random.Next() * grid * grid) % (grid * grid)
                    : o[6] > 0.8 && random.Next() < PlantTables.Twigs ? PlantTables.TwigTile : (int)Math.Floor(random.Next() * 2);
                var corner = new Vector2(tile % grid, tile / grid) / grid;
                float span = 1f / grid;
                double vary = 0.85 + random.Next() * 0.3;
                Color shade = Grey(Open(o[6], n.y) * vary);
                Vector3 an = a.normalized;
                var tangent = new Vector4(an.x, an.y, an.z, 1f);
                int i0 = l.Add(at - a - b, n, corner, shade, tangent);
                int i1 = l.Add(at + a - b, n, corner + new Vector2(span, 0), shade, tangent);
                int i2 = l.Add(at + a + b, n, corner + new Vector2(span, span), shade, tangent);
                int i3 = l.Add(at - a + b, n, corner + new Vector2(0, span), shade, tangent);
                l.Sub[2].AddRange(new[] { i0, i1, i2, i0, i2, i3 });
            }
            var mesh = new Mesh { name = "round_" + kind.Name + "_" + seed, hideFlags = HideFlags.DontSave };
            mesh.indexFormat = l.P.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(l.P); mesh.SetNormals(l.N); mesh.SetTangents(l.T); mesh.SetUVs(0, l.Uv); mesh.SetColors(l.C);
            mesh.subMeshCount = 3;
            for (int s = 0; s < 3; s++) mesh.SetTriangles(l.Sub[s], s, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        // the page's crown light without the sun: darker inside (depth 0) and beneath
        private static double Open(double depth, double ny) => (1 - PlantTables.TreesInner + PlantTables.TreesInner * depth * depth) * (0.72 + 0.28 * ny);

        private static Color Grey(double v) { float g = Mathf.Clamp01((float)v); return new Color(g, g, g, 1f); }

        private static Vector4 Tangent(Vector3 n)
        {
            Vector3 t = Vector3.Cross(Mathf.Abs(n.y) < 0.95f ? Vector3.up : Vector3.right, n).normalized;
            return new Vector4(t.x, t.y, t.z, 1f);
        }

        // (CrownPoint's facing for a point on a core: half the core's own roundness, half the crown's)
        private static Vector3 Facing(TreeKind kind, Vector3 own, Vector3 shares, out double whole)
        {
            double px = shares.x / kind.CrownWide, py = (shares.y - kind.CrownAt) / kind.CrownTall, pz = shares.z / kind.CrownWide;
            whole = Math.Sqrt(px * px + py * py + pz * pz);
            if (whole == 0) whole = 1;
            var f = new Vector3((float)(own.x * 0.45 + px / whole * 0.55), (float)(own.y * 0.45 + py / whole * 0.55), (float)(own.z * 0.45 + pz / whole * 0.55));
            return f.normalized;
        }

        private static void Tube(Lists l, Vector3 a, Vector3 b, float r0, float r1, int segments, int rings)
        {
            Vector3 axis = b - a;
            Vector3 up = axis.normalized;
            Vector3 side = Vector3.Cross(Mathf.Abs(up.y) < 0.95f ? Vector3.up : Vector3.right, up).normalized;
            Vector3 other = Vector3.Cross(up, side);
            float length = axis.magnitude;
            int first = l.P.Count;
            for (int k = 0; k <= rings; k++)
            {
                float t = (float)k / rings;
                Vector3 centre = a + axis * t;
                float r = Mathf.Lerp(r0, r1, t);
                for (int i = 0; i <= segments; i++)
                {
                    float an = i * Mathf.PI * 2 / segments;
                    Vector3 n = side * Mathf.Cos(an) + other * Mathf.Sin(an);
                    Vector3 tg = Vector3.Cross(up, n);
                    Vector3 at = centre + n * r;
                    l.Add(at, n, new Vector2((float)i / segments, length * t / 1.5f), Grey(Mathf.Lerp(FootShade, 1f, Mathf.Clamp01((at.y + 0.1f) / FootRise))), new Vector4(tg.x, tg.y, tg.z, 1f));
                }
            }
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < segments; i++)
                {
                    int p0 = first + k * (segments + 1) + i, p1 = p0 + 1, q0 = p0 + segments + 1, q1 = q0 + 1;
                    l.Sub[0].AddRange(new[] { p0, q0, p1, p1, q0, q1 });
                }
        }

        // a unit icosphere subdivided <paramref name="level"/> times
        private static (Vector3[], int[]) Ico(int level)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            for (int s = 0; s < level; s++)
            {
                var mid = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(key, out int at)) return at;
                    v.Add(((v[a] + v[b]) * 0.5f).normalized);
                    return mid[key] = v.Count - 1;
                }
                var next = new List<int>();
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = next;
            }
            return (v.ToArray(), f.ToArray());
        }
    }
}
