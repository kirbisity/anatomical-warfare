using System;
using Hacs.Sim;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Player
{
    /// <summary>
    /// The rings at the men's feet (src/siderings.js): one mesh of a square a man, laid on the ground he stands on and drawn in one call however many they are; the ring itself is the
    /// shader's. Fainter for a man down, none for one out, hidden, or fled; each fades in and out over a third of a second, and a ring close to the eye fades from the picture.
    /// </summary>
    internal sealed class SideRings
    {
        // (siderings.js SIDE_RINGS: m over the floor; the square's half side; a man down; the fade per second)
        private const float Lift = 0.03f, Half = 0.5f, Down = 0.6f, Fade = 3f;

        private static readonly int GainId = Shader.PropertyToID("_Gain");

        private readonly GameObject _object;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private Vector3[] _at = Array.Empty<Vector3>();
        private Color32[] _colours = Array.Empty<Color32>();
        private float[] _strength = Array.Empty<float>();
        // (the ground under each man, asked again only once he has gone a hand's breadth: 500 men standing ask nothing)
        private Vector3[] _stood = Array.Empty<Vector3>();
        private LiveJsFrames _bout;

        public SideRings()
        {
            Shader shader = Resources.Load<Shader>("BattleHud/SideRings");
            if (shader == null) shader = Shader.Find("Hacs/Hud/SideRings");
            _material = new Material(shader) { hideFlags = HideFlags.DontSave };
            _mesh = new Mesh { hideFlags = HideFlags.DontSave, name = "Side rings" };
            _mesh.MarkDynamic();
            _object = new GameObject("Side rings") { hideFlags = HideFlags.DontSave };
            _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = _object.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>A man's strength: 1 up, <see cref="Down"/> while he is down, 0 out or not to be told of.</summary>
        public static float StrengthOf(int state, bool unseen) => unseen || state == FrameFlags.Out ? 0f : state == FrameFlags.Down ? Down : 1f;

        private void Make(int men)
        {
            _at = new Vector3[men * 4];
            _colours = new Color32[men * 4];
            _strength = new float[men];
            _stood = new Vector3[men];
            for (int i = 0; i < men; i++) _stood[i].x = float.NaN;
            var uv = new Vector2[men * 4];
            var triangles = new int[men * 6];
            for (int i = 0; i < men; i++)
            {
                int v = i * 4, t = i * 6;
                uv[v] = new Vector2(-1f, -1f); uv[v + 1] = new Vector2(-1f, 1f); uv[v + 2] = new Vector2(1f, 1f); uv[v + 3] = new Vector2(1f, -1f);
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2; triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            _mesh.Clear();
            _mesh.indexFormat = men * 4 > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _mesh.vertices = _at;
            _mesh.uv = uv;
            _mesh.triangles = triangles;
        }

        public void Draw(LiveJsFrames bout, FrameBuffer drawn, bool[] unseen, Camera cam)
        {
            int men = Mathf.Min(bout.FighterCount, drawn.FighterCount);
            // (a new fight: each at his own strength at once, not faded in from the last one's)
            bool fresh = !ReferenceEquals(bout, _bout) || !_object.activeSelf;
            if (_strength.Length != men) { Make(men); fresh = true; }
            if (!ReferenceEquals(bout, _bout)) for (int i = 0; i < men; i++) _stood[i].x = float.NaN;
            _bout = bout;
            if (!_object.activeSelf) _object.SetActive(true);
            float step = Mathf.Min(1f, Fade * Mathf.Max(Time.unscaledDeltaTime, 1f / 60f));
            for (int i = 0; i < men; i++)
            {
                float want = StrengthOf(FrameFlags.State(drawn.Flags[i]), unseen != null && i < unseen.Length && unseen[i]);
                _strength[i] = fresh ? want : _strength[i] + (want - _strength[i]) * step;
                int v = i * 4;
                Vector3 hips = drawn.Particle(i, P.Pelvis);
                float x = hips.x, z = hips.z;
                Vector3 stood = _stood[i];
                if (_strength[i] > 0f && !((x - stood.x) * (x - stood.x) + (z - stood.z) * (z - stood.z) < 0.01f)) _stood[i] = stood = new Vector3(x, ShowcaseDirector.GroundAt(hips), z);
                float y = stood.y + Lift;
                _at[v] = new Vector3(x - Half, y, z - Half); _at[v + 1] = new Vector3(x - Half, y, z + Half);
                _at[v + 2] = new Vector3(x + Half, y, z + Half); _at[v + 3] = new Vector3(x + Half, y, z - Half);
                Color32 colour = HudKit.Side(bout.Fighter(i).Corner == 0);
                colour.a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(_strength[i]));
                _colours[v] = _colours[v + 1] = _colours[v + 2] = _colours[v + 3] = colour;
            }
            _mesh.vertices = _at;
            _mesh.colors32 = _colours;
            _mesh.bounds = new Bounds(cam.transform.position, Vector3.one * 4000f);
            // (as bright on the screen by night as by day: the picture's exposure taken off again)
            _material.SetFloat(GainId, Mathf.Pow(2f, -ShowcaseDirector.ExposureNow));
        }

        public void Hide() { if (_object != null && _object.activeSelf) _object.SetActive(false); }

        public void Destroy()
        {
            foreach (UnityEngine.Object o in new UnityEngine.Object[] { _object, _mesh, _material }) if (o != null) UnityEngine.Object.Destroy(o);
        }
    }
}
