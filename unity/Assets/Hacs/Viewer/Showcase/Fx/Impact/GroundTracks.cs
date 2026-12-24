using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// (12-24) The marks left in ground that keeps them: snow's footprints, the hollow where a man fell, the scuff where he was dragged. The plan says where and when
    /// (<see cref="ImpactPlan.Prints"/>, from the record's frames: the same men as the ground's dust, the two and the nearest to them, so a battle of five hundred costs
    /// what a duel does); this lays one quad a mark in one mesh, the last <see cref="Most"/> of them, drawn by Hacs/Places/GroundTracks (a hollow shaded by the scene's
    /// sun). What is shown is what the plan had pressed by the playhead's time, so a seek back takes the later marks away. Any place takes it by its PlaceDress.Tracks.
    /// </summary>
    public sealed class GroundTracks
    {
        public const int Most = 1536;
        /// <summary>The look, live: the floor's shade, the walls' relief, the shade's blue, a foot's width over its length, how far over the ground a mark is laid (m).</summary>
        public static float Shade = 0.22f, Relief = 0.5f, Cool = 0.06f, FootWide = 0.44f, Lift = 0.012f;

        private readonly GameObject _object;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly Texture2D _texture;
        private readonly Vector3[] _at = new Vector3[Most * 4];
        private readonly Vector2[] _uv = new Vector2[Most * 4], _turn = new Vector2[Most * 4];
        private readonly Color32[] _deep = new Color32[Most * 4];
        private readonly float _depth;
        private int _count = -1;

        /// <summary>Marks drawn now.</summary>
        public int Shown => Mathf.Clamp(_count, 0, Most);

        private static readonly int ShadeId = Shader.PropertyToID("_Shade"), ReliefId = Shader.PropertyToID("_Relief"), CoolId = Shader.PropertyToID("_Cool");

        public GroundTracks(Transform parent, float depth)
        {
            _depth = Mathf.Clamp01(depth);
            _texture = Bake(64);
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
        /// A hollow's slope and depth in its own square: a sole's outline (wider at the toe, y along the way), a flat floor, a wall round it and a low rim of pushed-up
        /// snow outside. rg: the slope (0.5: level), a: how far down.
        /// </summary>
        private static Texture2D Bake(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            float Height(float x, float y)
            {
                float wide = 0.7f + 0.12f * y;
                float r = Mathf.Sqrt(x * x / (wide * wide) + y * y / 0.72f);
                float floor = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.95f - r) / 0.3f));
                float rim = Mathf.Exp(-(r - 1.02f) * (r - 1.02f) * 40f) * 0.22f;
                return rim - floor;
            }
            var pixels = new Color32[size * size];
            float e = 2f / size;
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float x = (i + 0.5f) / size * 2f - 1f, y = (j + 0.5f) / size * 2f - 1f;
                    float edge = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(y))) * 8f);
                    float dx = (Height(x + e, y) - Height(x - e, y)) / (2f * e), dy = (Height(x, y + e) - Height(x, y - e)) / (2f * e);
                    // (the normal's lie on the ground: against the slope)
                    float nx = Mathf.Clamp(-dx * 0.22f, -1f, 1f) * edge, ny = Mathf.Clamp(-dy * 0.22f, -1f, 1f) * edge;
                    float down = Mathf.Clamp01(-Height(x, y)) * edge;
                    pixels[j * size + i] = new Color32((byte)Mathf.RoundToInt((nx * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((ny * 0.5f + 0.5f) * 255f), 0, (byte)Mathf.RoundToInt(down * 255f));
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
            float half = p.Size * 0.5f * 1.25f, across = p.Foot ? half * FootWide / 0.7f : half;
            var along = new Vector3(wx, 0f, wz) * half;
            var side = new Vector3(wz, 0f, -wx) * across;
            Vector3 at = p.At + Vector3.up * Lift;
            _at[v] = at - side - along; _at[v + 1] = at - side + along; _at[v + 2] = at + side + along; _at[v + 3] = at + side - along;
            // (the texture's x lies along `side`, its y along `along`: the turn that takes its slope to the world's x and z)
            var turnTo = new Vector2(wz, -wx);
            byte deep = (byte)Mathf.RoundToInt(255f * _depth * (p.Foot ? 1f : 0.8f));
            for (int k = 0; k < 4; k++) { _turn[v + k] = turnTo; _deep[v + k] = new Color32(255, 255, 255, deep); }
        }

        /// <summary>Show the marks pressed by <paramref name="seconds"/>: the last <see cref="Most"/> of them.</summary>
        public void Show(List<ImpactPlan.Print> prints, float seconds)
        {
            _material.SetFloat(ShadeId, Shade);
            _material.SetFloat(ReliefId, Relief);
            _material.SetFloat(CoolId, Cool);
            int count = ImpactPlan.First(prints, x => x.Seconds, seconds + 1e-5f);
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
