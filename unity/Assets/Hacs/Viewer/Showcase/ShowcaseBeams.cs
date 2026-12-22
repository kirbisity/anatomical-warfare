using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// (round 2) The sun's beams under the storm's break, in the world: under a weather whose finish asks for them (PlaceWeatherLook.Beams: the storm breaking over the
    /// meadow), soft sheets of lit air along the sun's ray from the cloud's base down onto the land, in the sun's quarter of the field, each turned to face the eye
    /// (Places/Resources/ShowcaseBeams.shader). Seen toward the sun they fan down from the break over the land as the owner's meadow reference has them; the screen's
    /// shafts (ShowcaseShafts) smeared the whole bright sky into a cream wall. One mesh, one draw.
    /// </summary>
    public sealed class ShowcaseBeams
    {
        private static readonly int AxisId = Shader.PropertyToID("_HacsBeamAxis"), TintId = Shader.PropertyToID("_HacsBeamTint");

        /// <summary>The beams' feet from the field's middle (m, nearest and farthest), their spread either side of the sun's way (degrees), the cloud's base over the land (m), their widths (m), and the fade near the eye (m).</summary>
        public static float Near = 250f, Far = 2600f, Spread = 38f, Base = 650f, Thin = 70f, Wide = 300f, Fade = 120f;   // (live5: 70 and 300, were 30 and 160: thin bright lines, where the reference's rays are broad and soft)
        /// <summary>The beams' light times this (over the finish's).</summary>
        public static float Gain = 1f;

        private GameObject _object;
        private Mesh _mesh;
        private Material _material;
        private string _made;

        /// <summary>Put <paramref name="count"/> beams under <paramref name="parent"/> about <paramref name="middle"/> in <paramref name="sun"/>'s light at <paramref name="strength"/> (0: none).</summary>
        public void Apply(Transform parent, Light sun, float strength, int count, Vector3 middle, int seed)
        {
            if (strength <= 0f || count <= 0 || sun == null || !sun.enabled) { Off(); return; }
            Vector3 toSun = -sun.transform.forward;
            if (toSun.y < 0.05f) { Off(); return; }
            if (_material == null)
            {
                Shader shader = Shader.Find("Hacs/Showcase/Beams");
                if (shader == null || !shader.isSupported) return;
                _material = new Material(shader) { hideFlags = HideFlags.DontSave };
            }
            string made = count + "|" + seed + "|" + toSun.ToString("F3") + "|" + middle.ToString("F0") + "|" + Near + "|" + Far + "|" + Spread + "|" + Base + "|" + Thin + "|" + Wide;
            if (_mesh == null || made != _made) { Build(toSun, count, middle, seed); _made = made; }
            if (_object == null)
            {
                _object = new GameObject("Sun beams") { hideFlags = HideFlags.DontSave };
                _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
                var renderer = _object.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            _object.transform.SetParent(parent, false);
            _object.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _object.GetComponent<MeshFilter>().sharedMesh = _mesh;
            _object.SetActive(true);
            Color s = sun.color.linear * sun.intensity * strength * Gain;
            _material.SetVector(AxisId, new Vector4(toSun.x, toSun.y, toSun.z, Fade));
            _material.SetVector(TintId, new Vector4(s.r, s.g, s.b, 1f));
        }

        public void Off()
        {
            if (_object != null) _object.SetActive(false);
        }

        public void Destroy()
        {
            if (_object != null) Object.Destroy(_object);
            if (_mesh != null) Object.Destroy(_mesh);
            if (_material != null) Object.Destroy(_material);
            _object = null; _mesh = null; _material = null; _made = null;
        }

        private void Build(Vector3 toSun, int count, Vector3 middle, int seed)
        {
            var random = new System.Random(seed);
            float R() => (float)random.NextDouble();
            Vector3 flat = new Vector3(toSun.x, 0f, toSun.z).normalized;
            var positions = new Vector3[count * 4];
            var uv = new Vector2[count * 4];
            var beam = new Vector4[count * 4];
            var triangles = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                // (the feet strewn over the sun's quarter, more of them far off where the eye sees the beams side by side)
                float d = Mathf.Lerp(Near, Far, Mathf.Sqrt(R()));
                Vector3 way = Quaternion.Euler(0f, (R() * 2f - 1f) * Spread, 0f) * flat;
                Vector3 foot = middle + way * d;
                foot.y = middle.y;
                // (the top at the cloud's base up the sun's ray; the foot sunk well under the land, the scene's depth fades it where it meets the ground)
                float rise = Base * Mathf.Lerp(0.8f, 1.2f, R());
                Vector3 top = foot + toSun * (rise / toSun.y);
                Vector3 under = foot - toSun * (300f / toSun.y);
                float width = Mathf.Lerp(Thin, Wide, R() * R());
                float light = Mathf.Lerp(0.35f, 1f, R());
                float streaks = R() * 10f;
                int v = i * 4;
                positions[v] = top; positions[v + 1] = top; positions[v + 2] = under; positions[v + 3] = under;
                uv[v] = new Vector2(-1f, 0f); uv[v + 1] = new Vector2(1f, 0f); uv[v + 2] = new Vector2(1f, 1f); uv[v + 3] = new Vector2(-1f, 1f);
                for (int k = 0; k < 4; k++) beam[v + k] = new Vector4(width, light, streaks, 0f);
                int t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            if (_mesh == null) _mesh = new Mesh { name = "Sun beams", hideFlags = HideFlags.DontSave };
            _mesh.Clear();
            _mesh.vertices = positions;
            _mesh.uv = uv;
            _mesh.SetUVs(1, beam);
            _mesh.triangles = triangles;
            // (the sheets turn to the eye in the vertex shader: the bounds padded by the widest)
            Bounds b = new Bounds(middle, Vector3.zero);
            foreach (Vector3 p in positions) b.Encapsulate(p);
            b.Expand(Wide * 2f);
            _mesh.bounds = b;
        }
    }
}
