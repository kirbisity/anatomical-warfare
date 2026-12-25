using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// (12-24) The marks left in ground that keeps them: snow's footprints, the hollow where a man fell, the scuff where he was dragged. The plan says where and when
    /// (<see cref="ImpactPlan.Prints"/>, from the record's frames: the same men as the ground's dust, the two and the nearest to them, so a battle of five hundred costs
    /// what a duel does); this lays one quad a mark in one mesh, the last <see cref="Most"/> of them (a duel's all), drawn by Hacs/Places/GroundTracks (a hollow shaded by the scene's
    /// sun). What is shown is what the plan had pressed by the playhead's time, so a seek back takes the later marks away. Any place takes it by its PlaceDress.Tracks.
    /// </summary>
    public sealed class GroundTracks
    {
        /// <summary>The marks kept: a duel's every step for some ten minutes (two men, some six marks a second between them); a battle's last few minutes round the two.</summary>
        public const int Most = 8192;
        /// <summary>The look, live: the floor's shade, the walls' relief, the shade's blue, a foot's width over its length, how far over the ground a mark is laid (m), a mark's square over the foot's length (the snow gives round a boot).</summary>
        public static float Shade = 0.60f, Relief = 0.65f, Cool = 0.18f, FootWide = 0.36f, Lift = 0.012f, Broad = 1.1f;   // (12-25: Broad 1.45 made a sole 34 cm long; at 1.1 it is 26)

        private readonly GameObject _object;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly Texture2D _texture;
        private readonly Vector3[] _at = new Vector3[Most * 4];
        private readonly Vector2[] _uv = new Vector2[Most * 4], _turn = new Vector2[Most * 4];
        private readonly Color32[] _deep = new Color32[Most * 4];
        private readonly float _depth;
        private int _count = -1;

        /// <summary>
        /// Whose feet are bare or wrapped in cloth, by his number (set by who knows: a story's row; null: nobody's): his print is a soft oval, shorter and broader for its length, with no heel and no waist,
        /// so that it is told from a shod man's beside it.
        /// </summary>
        public static System.Func<int, bool> Unshod;
        /// <summary>
        /// That print's length (m) by the man, cloth included (set with <see cref="Unshod"/>; null or 0: a shod print's length times <see cref="UnshodLong"/>), and its
        /// width over its length. (12-25: it has a square of its own in the texture, a hollow without waist and a row of toes, filling it as the sole fills its own,
        /// so the same length now needs 1 where the borrowed round hollow needed 0.88.)
        /// </summary>
        public static System.Func<int, float> UnshodMetres;
        public static float UnshodLong = 1f, UnshodWide = 0.48f;
        /// <summary>How much of a mark's square the foot in it takes, heel to toe.</summary>
        private const float Filled = 0.79f;

        /// <summary>Marks drawn now.</summary>
        public int Shown => Mathf.Clamp(_count, 0, Most);
        /// <summary>The marks last shown and the plan's prints, for the live tuner's `get`.</summary>
        public static int SeenShown, SeenPrints;

        private static readonly int ShadeId = Shader.PropertyToID("_Shade"), ReliefId = Shader.PropertyToID("_Relief"), CoolId = Shader.PropertyToID("_Cool");

        public GroundTracks(Transform parent, float depth)
        {
            _depth = Mathf.Clamp01(depth);
            _texture = Bake(128);
            Shader shader = Resources.Load<Shader>("GroundTracks");
            if (shader == null) shader = Shader.Find("Hacs/Places/GroundTracks");
            _material = new Material(shader) { hideFlags = HideFlags.DontSave, mainTexture = _texture };
            _mesh = new Mesh { hideFlags = HideFlags.DontSave, name = "Ground tracks" };
            _mesh.MarkDynamic();
            var triangles = new int[Most * 6];
            for (int i = 0; i < Most; i++)
            {
                int v = i * 4, t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2; triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
                _uv[v] = new Vector2(0f, 0f); _uv[v + 1] = new Vector2(0f, 1f); _uv[v + 2] = new Vector2(1f, 1f); _uv[v + 3] = new Vector2(1f, 0f);
            }
            _mesh.vertices = _at;
            _mesh.uv = _uv;
            _mesh.uv2 = _turn;
            _mesh.colors32 = _deep;
            _mesh.triangles = triangles;
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(4000f, 400f, 4000f));
            _object = new GameObject("Ground tracks") { hideFlags = HideFlags.DontSave };
            _object.transform.SetParent(parent, false);
            _object.transform.position = Vector3.zero;
            _object.transform.rotation = Quaternion.identity;
            _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = _object.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>
        /// Three hollows side by side (12-25: the third, a bare or cloth-wrapped foot's soft oval), each in its own square of the texture: a shod sole (the web's living.js livingFoot: a heel and a broader forefoot joined by a
        /// narrower waist, y along the way) and a round hollow (a body's, a scuff's). Each a flat packed floor, a wall round it and a low rim of pushed-up snow outside.
        /// rg: the slope (0.5: level), a: how far down.
        /// </summary>
        private static Texture2D Bake(int size)
        {
            var texture = new Texture2D(size * 3, size, TextureFormat.RGBA32, true, true) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            // (12-25, after the owner's lead played the Last Night: the first marks were presses in plasticine, a smooth outline, a flat floor and a whole shining
            // rim, and a fallen man's were coins lying over one another. Dry snow a hand deep breaks: the outline is ragged, the floor soft and uneven, what the
            // foot pushed out lies in crumbs and short broken ridges and not in a ring, and where a body went down or many trod it is churned, clods and holes)
            float Noise(float x, float y, float f, int seed)
            {
                float u = x * f + 31.7f * seed, v = y * f + 17.3f * seed;
                int iu = Mathf.FloorToInt(u), iv = Mathf.FloorToInt(v);
                float fu = u - iu, fv = v - iv;
                fu = fu * fu * (3f - 2f * fu); fv = fv * fv * (3f - 2f * fv);
                float Cell(int a, int b) { uint h = (uint)(a * 374761393 + b * 668265263 + seed * 2246822519u); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
                return Mathf.Lerp(Mathf.Lerp(Cell(iu, iv), Cell(iu + 1, iv), fu), Mathf.Lerp(Cell(iu, iv + 1), Cell(iu + 1, iv + 1), fu), fv);
            }
            // (how far inside the outline, in the square's units: over 0 inside)
            float Inside(float x, float y, int kind)
            {
                float broken = 0.05f * (Noise(x, y, 5f, 1) - 0.5f) + 0.035f * (Noise(x, y, 11f, 2) - 0.5f);
                // (the churned patch: no circle, a lobed blotch, each one's own by its turn on the ground)
                if (kind == 1) return 0.7f - Mathf.Sqrt(x * x + y * y) * (1f + 0.5f * (Noise(x, y, 1.9f, 3) - 0.5f)) + 2.2f * broken;
                // (a foot wrapped in turns of hemp, no sole: one hollow without a break, the heel round and hardly narrower than the middle, a little broader at the
                // ball, no heel edge and no waist; blunter than the boot's, so less ragged too. Its toes are Height's)
                if (kind == 2) { float w = 0.7f + 0.1f * (y + 0.12f); return (1f - Mathf.Sqrt(x * x / (w * w) + (y + 0.12f) * (y + 0.12f) / (0.68f * 0.68f))) * 0.4f + 0.6f * broken; }
                float heel = 1f - Mathf.Sqrt(x * x / (0.36f * 0.36f) + (y + 0.42f) * (y + 0.42f) / (0.38f * 0.38f));
                float fore = 1f - Mathf.Sqrt(x * x / (0.46f * 0.46f) + (y - 0.24f) * (y - 0.24f) / (0.54f * 0.54f));
                // (joined smoothly: the waist between them stays pressed, narrower)
                float k = 0.6f, h = Mathf.Clamp01(0.5f + 0.5f * (fore - heel) / k);
                return (Mathf.Lerp(heel, fore, h) + k * h * (1f - h)) * 0.36f + broken;
            }
            float Height(float x, float y, int kind)
            {
                float d = Inside(x, y, kind);
                // (crumbs thrown out round it: small, unlike, thinning within a hand of the edge)
                float crumb = Mathf.Clamp01((Noise(x, y, 15f, 4) - 0.7f) / 0.3f) * Mathf.Clamp01(1f + d / 0.3f) * Mathf.Clamp01(-d / 0.03f);
                if (kind == 1)
                {
                    // (churned: down unevenly, clods left standing in it, a low broken heave at its edge)
                    float churn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 0.28f)) * (0.3f + 0.7f * Noise(x, y, 4.5f, 5));
                    churn -= 0.3f * Mathf.Clamp01((Noise(x, y, 10f, 6) - 0.58f) / 0.42f) * churn;
                    float heave = Mathf.Exp(-(d + 0.08f) * (d + 0.08f) * 90f) * 0.1f * Noise(x, y, 7f, 7) * (1f - churn);
                    return heave + 0.07f * crumb - churn;
                }
                if (kind == 2)
                {
                    // (soft walls, a shallower floor; across it one or two faint ridges where the turns of cloth lay; before it a row of five toes, each a small
                    // dimple, the middle ones furthest forward, and the short drag they leave: what tells it from a shod man's beside it, with the missing waist)
                    float bed = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 0.26f + 0.04f)) * (0.66f + 0.2f * Noise(x, y, 5f, 10));
                    foreach (float turn in new[] { -0.3f, 0.12f }) { float across = (y - turn - 0.14f * x) / 0.04f; bed *= 1f - 0.16f * Mathf.Exp(-across * across); }
                    for (int toe = 0; toe < 5; toe++)
                    {
                        float tx = -0.46f + 0.23f * toe, ty = 0.6f + 0.11f * (1f - tx * tx / 0.25f), r = toe == 0 || toe == 4 ? 0.11f : 0.135f;
                        float dip = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - Mathf.Sqrt((x - tx) * (x - tx) + (y - ty) * (y - ty)) / r));
                        bed = Mathf.Max(bed, 0.5f * dip);
                    }
                    bed = Mathf.Max(bed, 0.16f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - Mathf.Sqrt(x * x / (0.36f * 0.36f) + (y - 0.84f) * (y - 0.84f) / (0.1f * 0.1f))) / 0.6f)));
                    float low = Mathf.Exp(-(d + 0.10f) * (d + 0.10f) * 130f) * 0.06f * Mathf.Clamp01((Noise(x, y, 6.5f, 11) - 0.35f) / 0.4f) * (1f - bed);
                    return low + 0.04f * crumb - bed;
                }
                // (a soft floor: the wall slumps in and the packed snow under the sole is not level)
                float floor = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 0.2f + 0.06f)) * (0.74f + 0.26f * Noise(x, y, 6f, 8));
                // (a boot's toe drags out of it: a shallow groove before the forefoot)
                if (kind == 0) floor = Mathf.Max(floor, 0.4f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - Mathf.Sqrt(x * x / (0.2f * 0.2f) + (y - 0.62f) * (y - 0.62f) / (0.32f * 0.32f))) / 0.5f)));
                // (what was pushed up: short ridges where the noise has them, a third of the old ring's height, none elsewhere)
                float rim = Mathf.Exp(-(d + 0.10f) * (d + 0.10f) * 130f) * 0.11f * Mathf.Clamp01((Noise(x, y, 6.5f, 9) - 0.35f) / 0.4f) * (1f - floor);
                return rim + 0.06f * crumb - floor;
            }
            var pixels = new Color32[size * 3 * size];
            float e = 2f / size;
            for (int half = 0; half < 3; half++)
                for (int j = 0; j < size; j++)
                    for (int i = 0; i < size; i++)
                    {
                        float x = (i + 0.5f) / size * 2f - 1f, y = (j + 0.5f) / size * 2f - 1f;
                        float edge = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(y))) * 8f);
                        float dx = (Height(x + e, y, half) - Height(x - e, y, half)) / (2f * e), dy = (Height(x, y + e, half) - Height(x, y - e, half)) / (2f * e);
                        // (the normal's lie on the ground: against the slope)
                        float nx = Mathf.Clamp(-dx * 0.16f, -1f, 1f) * edge, ny = Mathf.Clamp(-dy * 0.16f, -1f, 1f) * edge;
                        float down = Mathf.Clamp01(-Height(x, y, half)) * edge;
                        pixels[j * size * 3 + half * size + i] = new Color32((byte)Mathf.RoundToInt((nx * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((ny * 0.5f + 0.5f) * 255f), 0, (byte)Mathf.RoundToInt(down * 255f));
                    }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private void Lay(int slot, in ImpactPlan.Print p)
        {
            int v = slot * 4;
            // (the mark's way on the ground; none: any, the same each time)
            float wx = p.WayX, wz = p.WayZ;
            if (wx * wx + wz * wz < 0.25f) { float turn = (p.At.x * 12.9898f + p.At.z * 78.233f) % 6.2832f; wx = Mathf.Cos(turn); wz = Mathf.Sin(turn); }
            bool unshod = p.Foot && Unshod != null && Unshod(p.Man), sole = p.Foot && !unshod;
            float own = unshod && UnshodMetres != null ? UnshodMetres(p.Man) : 0f;
            float half = own > 0f ? 0.5f * own / Filled : p.Size * 0.5f * Broad * (unshod ? UnshodLong : 1f), across = sole ? half * FootWide / 0.46f : unshod ? half * UnshodWide : half;
            var along = new Vector3(wx, 0f, wz) * half;
            var side = new Vector3(wz, 0f, -wx) * across;
            Vector3 at = p.At + Vector3.up * Lift;
            _at[v] = at - side - along; _at[v + 1] = at - side + along; _at[v + 2] = at + side + along; _at[v + 3] = at + side - along;
            // (the texture's x lies along `side`, its y along `along`: the turn that takes its slope to the world's x and z)
            var turnTo = new Vector2(wz, -wx);
            byte deep = (byte)Mathf.RoundToInt(255f * _depth * (p.Foot ? 1f : 0.8f));
            for (int k = 0; k < 4; k++) { _turn[v + k] = turnTo; _deep[v + k] = new Color32(255, 255, 255, deep); }
            // (the sole's square or the round hollow's)
            float u0 = sole ? 0f : unshod ? 2f / 3f : 1f / 3f, u1 = u0 + 1f / 3f;
            _uv[v] = new Vector2(u0, 0f); _uv[v + 1] = new Vector2(u0, 1f); _uv[v + 2] = new Vector2(u1, 1f); _uv[v + 3] = new Vector2(u1, 0f);
        }

        /// <summary>Show the marks pressed by <paramref name="seconds"/>: the last <see cref="Most"/> of them.</summary>
        public void Show(List<ImpactPlan.Print> prints, float seconds)
        {
            _material.SetFloat(ShadeId, Shade);
            _material.SetFloat(ReliefId, Relief);
            _material.SetFloat(CoolId, Cool);
            int count = ImpactPlan.First(prints, x => x.Seconds, seconds + 1e-5f);
            SeenShown = count; SeenPrints = prints.Count;
            if (count == _count) return;
            int from;
            if (_count < 0 || count < _count || count - _count >= Most)
            {
                // (a seek, or the first: every slot again)
                System.Array.Clear(_at, 0, _at.Length);
                from = Mathf.Max(0, count - Most);
            }
            else from = _count;
            for (int i = from; i < count; i++) Lay(i % Most, prints[i]);
            _count = count;
            _mesh.vertices = _at;
            _mesh.uv = _uv;
            _mesh.uv2 = _turn;
            _mesh.colors32 = _deep;
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(4000f, 400f, 4000f));
        }

        public void Destroy()
        {
            if (_object != null) Object.DestroyImmediate(_object);
            foreach (Object o in new Object[] { _mesh, _material, _texture }) if (o != null) Object.DestroyImmediate(o);
        }
    }
}
