using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// Low torn cloud over a night place (12-25, Dunnottar's story: its sky was "one flat dark blue sheet", and the meadow's storm deck gave a
    /// saturated blue and a black ground there). A plain layer and nothing more: one shallow dome of cloud a few hundred metres over the
    /// camera, going with it, drawn unlit and see-through in the night's own colours after everything solid, so it lights nothing, is in
    /// no reflection, and touches neither the exposure nor the ambient light. The cloud is a torn pattern (made once, it repeats without a
    /// seam) drifting slowly with the wind; overhead and to landward it is darker than the sky behind it, toward <see cref="Pale"/> (the
    /// sea, behind the rock) and low down it is a little paler, so the castle's roofs stand against it. NOT SEEN: written with no editor.
    /// </summary>
    public sealed class ScotsSky : MonoBehaviour
    {
        /// <summary>The cloud's dark and pale colours (linear, as the picture's own night sky is about 0.008, 0.014, 0.032), and how thick it lies (0..1).</summary>
        public static Color Dark = new Color(0.003f, 0.005f, 0.011f), Light = new Color(0.016f, 0.024f, 0.042f);
        public static float Cover = 0.8f;
        /// <summary>The way the paler sky lies (the picture's x, z: the open sea), the wind's drift (pattern lengths a second), the pattern's length (m).</summary>
        public static Vector2 Pale = new Vector2(1f, 0f), Drift = new Vector2(0.004f, 0.0015f);
        public static float Reach = 2400f, High = 380f, Pattern = 1500f;

        private const int Rings = 10, Spokes = 32;
        private Mesh _mesh;
        private Material _material;
        private Texture2D _cloud;
        private Vector3[] _points;
        private Vector2[] _uv;

        /// <summary>The layer stood under <paramref name="parent"/> (destroyed with it), or null where its shader is not to be had.</summary>
        public static ScotsSky Stand(Transform parent)
        {
            if (Shader.Find("Universal Render Pipeline/Particles/Unlit") == null) return null;
            var stood = new GameObject("night cloud") { hideFlags = HideFlags.DontSave };
            stood.transform.SetParent(parent, false);
            return stood.AddComponent<ScotsSky>();
        }

        private void Start()
        {
            // the torn pattern: three octaves of a lattice noise that wraps, white with the cloud in its alpha
            const int size = 256;
            _cloud = new Texture2D(size, size, TextureFormat.RGBA32, true) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float n = 0.55f * Lattice(u, v, 4, 11) + 0.3f * Lattice(u, v, 9, 23) + 0.15f * Lattice(u, v, 19, 37);
                    // torn: nothing under a threshold, ragged above it, never a full sheet
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.72f, n));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * a));
                }
            _cloud.SetPixels32(pixels);
            _cloud.Apply(true);

            _material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { hideFlags = HideFlags.DontSave, name = "night cloud" };
            _material.SetFloat("_Surface", 1);
            _material.SetFloat("_Blend", 0);
            _material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            _material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            _material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            _material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            _material.SetFloat("_ZWrite", 0);
            _material.SetFloat("_Cull", 0);
            _material.SetOverrideTag("RenderType", "Transparent");
            _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            // (after the sky and everything solid, before the rain and the spray)
            _material.renderQueue = (int)RenderQueue.Transparent - 10;
            _material.SetTexture("_BaseMap", _cloud);
            _material.SetColor("_BaseColor", Color.white);

            // a shallow dome: rings out from overhead to the horizon, falling as they go
            int count = 1 + Rings * Spokes;
            _points = new Vector3[count];
            _uv = new Vector2[count];
            var colours = new Color[count];
            var triangles = new int[(Spokes + (Rings - 1) * Spokes * 2) * 3];
            Vector2 pale = Pale.sqrMagnitude > 1e-6f ? Pale.normalized : Vector2.right;
            _points[0] = new Vector3(0f, High, 0f);
            colours[0] = Tone(0f, 0f);
            for (int r = 1; r <= Rings; r++)
                for (int s = 0; s < Spokes; s++)
                {
                    float out_ = (float)r / Rings, a = 2f * Mathf.PI * s / Spokes;
                    var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    _points[1 + (r - 1) * Spokes + s] = new Vector3(way.x * Reach * out_, High * (1f - out_ * out_), way.y * Reach * out_);
                    colours[1 + (r - 1) * Spokes + s] = Tone(out_, Vector2.Dot(way, pale));
                }
            int t = 0;
            for (int s = 0; s < Spokes; s++) { triangles[t++] = 0; triangles[t++] = 1 + s; triangles[t++] = 1 + (s + 1) % Spokes; }
            for (int r = 1; r < Rings; r++)
                for (int s = 0; s < Spokes; s++)
                {
                    int a = 1 + (r - 1) * Spokes + s, b = 1 + (r - 1) * Spokes + (s + 1) % Spokes, c = a + Spokes, d = b + Spokes;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            _mesh = new Mesh { name = "night cloud", hideFlags = HideFlags.DontSave };
            _mesh.vertices = _points;
            _mesh.colors = colours;
            _mesh.uv = _uv;
            _mesh.triangles = triangles;
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(Reach * 2.2f, High * 3f, Reach * 2.2f));
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var drawn = gameObject.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = _material;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            drawn.lightProbeUsage = LightProbeUsage.Off;
            drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // the cloud's colour at a point of the dome: darker than the sky overhead and to landward, paler low down toward the sea; gone at the rim
        private static Color Tone(float out_, float toSea)
        {
            float pale = Mathf.Clamp01(out_ * out_ * (0.35f + 0.65f * Mathf.Clamp01(0.5f + 0.5f * toSea)));
            Color c = Color.Lerp(Dark, Light, pale);
            c.a = Cover * Mathf.Clamp01((1f - out_) / 0.12f);
            return c;
        }

        // a noise of `cells` lattice squares across the pattern, 0..1, that wraps at the pattern's edge
        private static float Lattice(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float At(int i, int j)
            {
                unchecked
                {
                    uint h = (uint)(((i % cells + cells) % cells) * 374761393 + ((j % cells + cells) % cells) * 668265263 + seed * 2147483647);
                    h = (h ^ (h >> 13)) * 1274126177u;
                    return ((h ^ (h >> 16)) & 0xffff) / 65535f;
                }
            }
            return Mathf.Lerp(Mathf.Lerp(At(ix, iy), At(ix + 1, iy), fx), Mathf.Lerp(At(ix, iy + 1), At(ix + 1, iy + 1), fx), fy);
        }

        private void LateUpdate()
        {
            Camera eye = Camera.main;
            if (eye == null || _mesh == null) return;
            // (it goes with the camera, so its rim is always the horizon; the pattern stays where it is in the world and drifts with the wind)
            Vector3 at = eye.transform.position;
            transform.position = at;
            Vector2 drift = Drift * Time.time;
            for (int i = 0; i < _points.Length; i++)
                _uv[i] = new Vector2((at.x + _points[i].x) / Pattern + drift.x, (at.z + _points[i].z) / Pattern + drift.y);
            _mesh.uv = _uv;
        }

        private void OnDestroy()
        {
            if (_mesh != null) DestroyImmediate(_mesh);
            if (_material != null) DestroyImmediate(_material);
            if (_cloud != null) DestroyImmediate(_cloud);
        }
    }
}
