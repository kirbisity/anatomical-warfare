using UnityEngine;
using Hacs.Viewer.Env;
using Hacs.Viewer.Env.Plants;

namespace Hacs.Viewer
{
    /// <summary>
    /// The ground and its features (a few GameObjects: the ring's posts and ropes, the far hills), rebuilt for each fight. They share the one
    /// material, each its colour in a property block (the shader's instanced _Color): nothing made per feature outlives the fight.
    /// </summary>
    public sealed class ArenaView
    {
        private static readonly int ColourId = Shader.PropertyToID("_Color");
        private readonly Transform _root;
        private readonly Material _material;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Mesh _box = ViewerMeshes.Box(), _ball = ViewerMeshes.Ball(), _limb = ViewerMeshes.Limb();

        private readonly PlaceView _place;

        /// <summary>The features' renderers now standing (for tests).</summary>
        public int Features => _place.Spec != null ? _place.Features : _root.childCount;

        /// <summary>The place of the pilot fights standing as the page draws it (slice G8), or null: the arena is drawn from its features.</summary>
        public PlaceSpec Place => _place.Spec;

        /// <summary>
        /// The ground, overlay and sky materials are the scene's own (a player build has their shaders because the scene uses them); made here from the
        /// shaders only where the viewer was put together without them (the editor's tests).
        /// </summary>
        public ArenaView(Transform parent, Material material, Material ground = null, Material overlay = null, Material sky = null)
        {
            long lap = LoadLap.Now;
            var go = new GameObject("Arena");
            go.transform.SetParent(parent, false);
            _root = go.transform;
            _material = material;
            _place = new PlaceView(parent, material, ground ?? new Material(Shader.Find("Hacs/Ground")), overlay ?? new Material(Shader.Find("Hacs/Overlay")), sky ?? new Material(Shader.Find("Hacs/Sky")));
            LoadLap.Add("prepare: arena view", lap);
        }

        /// <summary>
        /// Light the scene as the place standing is lit (the page's hemisphere, key, rim, sun and fog; the camera's background): true. For an arena
        /// drawn from its features: the light as G1 had it, false.
        /// </summary>
        public bool ApplyLight(Camera camera)
        {
            LoadSteps.Drain(LightSteps(camera));
            return Lit;
        }

        /// <summary>What the last <see cref="LightSteps"/> came to (ApplyLight's answer).</summary>
        public bool Lit { get; private set; }

        /// <summary>The same in steps (LoadSteps).</summary>
        public System.Collections.IEnumerator LightSteps(Camera camera)
        {
            _env ??= new EnvRig(Shader.Find("Hacs/SkyEnv"), Shader.Find("Hacs/SteelCube"));
            yield return _place.LightSteps(camera, Official ? _env : null);
            Lit = _place.Lit;
            if (Lit)
            {
                if (!Official) _env.Off(camera);
                yield break;
            }
            _env.Off(camera);
            _place.ResetLight();
        }

        private EnvRig _env;

        /// <summary>The viewer is gone: the sky rig's own things with it (they are marked to outlive a scene).</summary>
        public void Dispose() { _env?.Dispose(); _env = null; }

        /// <summary>The plants of the open place standing in the official look (slice L3; planted with the place's land), or null (the classic look, the ring, an arena drawn from its features).</summary>
        public PlantScene Plants => _place.Plants;

        /// <summary>Leave the plants out (the bench's "before": the official look with the land alone).</summary>
        public static bool NoPlants { get => PlaceView.NoPlants; set => PlaceView.NoPlants = value; }

        /// <summary>
        /// Which look the places of the pilot fights are drawn in (slice L1): the official one (the open air's sky, haze and film, the probe-lite light rig; a hall's lamps) by default,
        /// or the classic one (the page's hemisphere, key, rim and painted sky). Takes effect at the next <see cref="Build"/> and <see cref="ApplyLight"/>.
        /// </summary>
        public bool Official { get => _place.Official; set => _place.Official = value; }

        /// <summary>The air's own frame state, once a frame (the fight's clock in s): the wind and clouds' travel, the sun's share, the meter.</summary>
        public void UpdateAir(Camera camera, double seconds, Vector3? target = null)
        {
            _env?.Update(camera, seconds);
            // a hall's steel mirrors the place pictured from where the fight is (probe-lite.js beforeFrame), before anything is drawn
            if (target.HasValue) _env?.Mirror(target.Value);
            _place.Plants?.Draw();
        }

        /// <summary>The land's bodies (L2): the spheres of the fighters nearest the camera, for the shade at their feet; only while a land stands.</summary>
        public void UpdateBodies(FrameBuffer drawn, Vector3 eye) { if (_place.Land != null) Hacs.Viewer.Land.LandBodies.Update(drawn, eye); }

        /// <summary>The official look's rig (null before a light is applied).</summary>
        public EnvRig Env => _env;

        /// <summary>The sky goes with the camera.</summary>
        public void Follow(Vector3 camera) => _place.Follow(camera);

        public void Build(ArenaInfo arena)
        {
            LoadLap.Opening();
            using (LoadLap.Time("place")) BuildPlace(arena);
        }

        private void BuildPlace(ArenaInfo arena)
        {
            for (int i = _root.childCount - 1; i >= 0; i--) { if (Application.isPlaying) Object.Destroy(_root.GetChild(i).gameObject); else Object.DestroyImmediate(_root.GetChild(i).gameObject); }
            // a place of the pilot fights is drawn as the page draws it; any other from the features the replay records
            if (_place.Build(arena)) return;
            // the floor: a slab far wider than any camera sees (the JS plain is a painted floor with far hills; the ring's is the dark floor 1.5 m under its canvas)
            Add(_box, new Vector3(0, arena.GroundY - 0.05f, 0), Quaternion.identity, new Vector3(6000f, 0.1f, 6000f), arena.Ground, false);
            if (!arena.Ring)
            {
                // the field itself, a shade lighter than the floor, as far as the arena's edge
                Color32 field = Lighten(arena.Ground, 1.08f);
                Add(_box, new Vector3(0, -0.01f, 0), Quaternion.identity, new Vector3(arena.HalfX * 2f, 0.03f, arena.HalfZ * 2f), field, false);
            }
            foreach (ArenaFeature f in arena.Features)
            {
                switch (f.Kind)
                {
                    case FeatureKind.Dome:
                        Add(_ball, f.P0, Quaternion.identity, new Vector3(f.Radius, f.P1.y, f.Radius), f.Colour, true);
                        break;
                    case FeatureKind.Bar:
                    {
                        Vector3 d = f.P1 - f.P0;
                        if (d.sqrMagnitude < 1e-8f) break;
                        Add(_limb, f.P0, Quaternion.FromToRotation(Vector3.up, d.normalized), new Vector3(f.Radius, d.magnitude, f.Radius), f.Colour, true);
                        break;
                    }
                    case FeatureKind.Box:
                        Add(_box, f.P0, Quaternion.identity, new Vector3(f.P1.x * 2f, f.P1.y * 2f, f.P1.z * 2f), f.Colour, true);
                        break;
                }
            }
        }

        private void Add(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, Color32 colour, bool casts)
        {
            var go = new GameObject("Feature");
            go.transform.SetParent(_root, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            _block.SetColor(ColourId, colour);
            renderer.SetPropertyBlock(_block);
            renderer.shadowCastingMode = casts ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }

        private static Color32 Lighten(Color32 c, float k) => new Color32((byte)Mathf.Min(255, c.r * k), (byte)Mathf.Min(255, c.g * k), (byte)Mathf.Min(255, c.b * k), 255);
    }
}
