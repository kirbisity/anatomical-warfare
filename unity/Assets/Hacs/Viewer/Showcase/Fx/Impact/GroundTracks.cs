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
        public static float Shade = 0.60f, Relief = 0.65f, Cool = 0.18f, FootWide = 0.36f, Lift = 0.012f, Broad = 1.45f;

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
        /// <summary>That print, of a shod one's length, and its width over its own length.</summary>
        public static float UnshodLong = 0.88f, UnshodWide = 0.43f;

        /// <summary>Marks drawn now.</summary>
        public int Shown => Mathf.Clamp(_count, 0, Most);
        /// <summary>The marks last shown and the plan's prints, for the live tuner's `get`.</summary>
        public static int SeenShown, SeenPrints;

        private static readonly int ShadeId = Shader.PropertyToID("_Shade"), ReliefId = Shader.PropertyToID("_Relief"), CoolId = Shader.PropertyToID("_Cool");

        public GroundTracks(Transform parent, float depth)
        {
            _depth = Mathf.Clamp01(depth);
            _texture = Bake(96);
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
        /// Two hollows side by side, each in its own square of the texture: a shod sole (the web's living.js livingFoot: a heel and a broader forefoot joined by a
        /// narrower waist, y along the way) and a round hollow (a body's, a scuff's). Each a flat packed floor, a wall round it and a low rim of pushed-up snow outside.
        /// rg: the slope (0.5: level), a: how far down.
        /// </summary>
        private static Texture2D Bake(int size)
        {
            var texture = new Texture2D(size * 2, size, TextureFormat.RGBA32, true, true) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            // (how far inside the outline, in the square's units: over 0 inside)
            float Inside(float x, float y, bool sole)
            {
                if (!sole) return 0.78f - Mathf.Sqrt(x * x + y * y);
                float heel = 1f - Mathf.Sqrt(x * x / (0.36f * 0.36f) + (y + 0.42f) * (y + 0.42f) / (0.38f * 0.38f));
                float fore = 1f - Mathf.Sqrt(x * x / (0.46f * 0.46f) + (y - 0.24f) * (y - 0.24f) / (0.54f * 0.54f));
                // (joined smoothly: the waist between them stays pressed, narrower)
                float k = 0.6f, h = Mathf.Clamp01(0.5f + 0.5f * (fore - heel) / k);
                return (Mathf.Lerp(heel, fore, h) + k * h * (1f - h)) * 0.36f;
            }
            float Height(float x, float y, bool sole)
            {
                float d = Inside(x, y, sole);
                float floor = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 0.13f + 0.12f));
                // (a boot's toe drags out of it: a shallow groove before the forefoot)
                if (sole) floor = Mathf.Max(floor, 0.45f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - Mathf.Sqrt(x * x / (0.2f * 0.2f) + (y - 0.62f) * (y - 0.62f) / (0.32f * 0.32f))) / 0.5f)));
                float rim = Mathf.Exp(-(d + 0.10f) * (d + 0.10f) * 130f) * 0.30f * (1f - floor);
                return rim - floor;
            }
            var pixels = new Color32[size * 2 * size];
            float e = 2f / size;
            for (int half = 0; half < 2; half++)
                for (int j = 0; j < size; j++)
                    for (int i = 0; i < size; i++)
                    {
                        bool sole = half == 0;
                        float x = (i + 0.5f) / size * 2f - 1f, y = (j + 0.5f) / size * 2f - 1f;
                        float edge = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(y))) * 8f);
                        float dx = (Height(x + e, y, sole) - Height(x - e, y, sole)) / (2f * e), dy = (Height(x, y + e, sole) - Height(x, y - e, sole)) / (2f * e);
                        // (the normal's lie on the ground: against the slope)
                        float nx = Mathf.Clamp(-dx * 0.16f, -1f, 1f) * edge, ny = Mathf.Clamp(-dy * 0.16f, -1f, 1f) * edge;
                        float down = Mathf.Clamp01(-Height(x, y, sole)) * edge;
                        pixels[j * size * 2 + half * size + i] = new Color32((byte)Mathf.RoundToInt((nx * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((ny * 0.5f + 0.5f) * 255f), 0, (byte)Mathf.RoundToInt(down * 255f));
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
            float half = p.Size * 0.5f * Broad * (unshod ? UnshodLong : 1f), across = sole ? half * FootWide / 0.46f : unshod ? half * UnshodWide : half;
            var along = new Vector3(wx, 0f, wz) * half;
            var side = new Vector3(wz, 0f, -wx) * across;
            Vector3 at = p.At + Vector3.up * Lift;
            _at[v] = at - side - along; _at[v + 1] = at - side + along; _at[v + 2] = at + side + along; _at[v + 3] = at + side - along;
            // (the texture's x lies along `side`, its y along `along`: the turn that takes its slope to the world's x and z)
            var turnTo = new Vector2(wz, -wx);
            byte deep = (byte)Mathf.RoundToInt(255f * _depth * (p.Foot ? 1f : 0.8f));
            for (int k = 0; k < 4; k++) { _turn[v + k] = turnTo; _deep[v + k] = new Color32(255, 255, 255, deep); }
            // (the sole's square or the round hollow's)
            float u0 = sole ? 0f : 0.5f;
            _uv[v] = new Vector2(u0, 0f); _uv[v + 1] = new Vector2(u0, 1f); _uv[v + 2] = new Vector2(u0 + 0.5f, 1f); _uv[v + 3] = new Vector2(u0 + 0.5f, 0f);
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
