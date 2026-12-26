using System.Collections.Generic;
using UnityEngine;
using Hacs.Viewer.Env;
using UnityEngine.Rendering;
using Hacs.Viewer.Env.Plants;
using Hacs.Viewer.Land;

namespace Hacs.Viewer
{
    /// <summary>
    /// The places of the pilot fights as the JS page draws them (slice G8): the ring (render.js buildRing), the open field (buildField, with the field's own
    /// weather) and Sarhu (buildOpenPlain('sarhu'), props/plains.js plainsRidge): their ground, far hills, sky, litter and rail, and the light rig that
    /// goes with them (lightPlace, createScene's hemisphere, key, rim and sun, the fog). The numbers are <see cref="PlaceSpec"/> and
    /// <see cref="PlaceGeometry"/>'s; this makes the Unity objects of them. The JS world's axes are mirrored in z here (positions), as everywhere in the viewer.
    /// Built once for each fight opened; the materials are made once, the meshes and textures made for a place are released at the next.
    /// </summary>
    public sealed class PlaceView
    {
        private static readonly int ColourId = Shader.PropertyToID("_Color");
        /// <summary>The ring's key is its light (the places open to the sky have the sun, and a faint key whose hard cone would show on the ground in Unity: three softens its edge, penumbra 0.45: not gained). Unity's spot light falls off faster with distance than three's (inverse square against three's linear (1 - d / range) ^ 1.2): at the ring's 8 m from the key, about 2.6 times.</summary>
        private const float SpotGain = 2.6f;

        private readonly Transform _root;
        private readonly Material _instanced, _ground, _overlay, _sky;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly List<Object> _owned = new List<Object>();
        private readonly Light _key, _rim;
        private Light _sun;
        private Transform _skyBall;
        private PlaceSpec _spec;
        private bool _sunSaved;
        private Color _sunColour;
        private float _sunIntensity;
        private Quaternion _sunRotation;
        private LightShadows _sunShadows;

        /// <summary>The official look (slice L1): the open air's far hills, litter, track and painted sky are not drawn (the dome and the haze are the air's; the land is L2's), the ground reaches the horizon. Set before <see cref="Build"/>.</summary>
        public bool Official;

        /// <summary>The land standing (slice L2): the official look's ground for the field and Sarhu, null in a hall, the classic look or before a light is applied. Lands are kept for the next time the same place is built (making one takes seconds).</summary>
        public LandView Land { get; private set; }
        /// <summary>The plants of the open place standing in the official look (slice L3), or null; planted with the land, drawn once a frame.</summary>
        public PlantScene Plants { get; private set; }
        private readonly Dictionary<string, PlantScene> _planted = new Dictionary<string, PlantScene>();
        /// <summary>Leave the plants out (the bench's "before": the official look as the land alone has it).</summary>
        public static bool NoPlants;

        /// <summary>
        /// The weather a place's open air is drawn under, and its variant (the showcase's: PlaceLookApplier's resolved weather for the place, a battle card's or a
        /// custom battle's pick); null, or a null weather: the place's own (EnvRig.Apply).
        /// </summary>
        public static System.Func<string, (EnvWeather Weather, string Variant)> WeatherOf;
        /// <summary>(12-22) The open air a place is lit by where it is not its own (an asked hour's day: PlaceLookApplier.AirOf); null, or null given: its own.</summary>
        public static System.Func<string, EnvPlace> AirOf;
        /// <summary>Leave the paddock rail out (the unit sheets' captures: the rail crossed the figure; Fable review 1, B #12). Capture only: a fight keeps it.</summary>
        public static bool NoRail;
        private readonly Dictionary<string, LandView> _lands = new Dictionary<string, LandView>();

        /// <summary>The scene's sun light, once a place has been lit (null before).</summary>
        public Light Sun => _sun;

        /// <summary>The place now standing (null: none of the places this draws).</summary>
        public PlaceSpec Spec => _spec;

        /// <summary>The objects standing (for tests).</summary>
        public int Features => _root.childCount;

        public PlaceView(Transform parent, Material instanced, Material ground, Material overlay, Material sky)
        {
            var go = new GameObject("Place");
            go.transform.SetParent(parent, false);
            _root = go.transform;
            _instanced = instanced;
            _ground = ground;
            _overlay = overlay;
            _sky = sky;
            _key = MakeLight("Place key", LightType.Spot);
            _rim = MakeLight("Place rim", LightType.Directional);
        }

        private Light MakeLight(string name, LightType type)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.parent, false);
            var light = go.AddComponent<Light>();
            light.type = type;
            light.enabled = false;
            return light;
        }

        // ---- the place

        /// <summary>Clear what the last place made, and (when <paramref name="arena"/> is one this draws) build it.</summary>
        public bool Build(ArenaInfo arena)
        {
            Clear();
            _spec = PlaceSpec.Drawn(arena.Place) ? PlaceSpec.Of(arena.Place, arena.HalfX, arena.HalfZ) : null;
            if (_spec == null) return false;
            // the ring is built round WORLD.ringHalf; the recording holds it as a float
            if (_spec.Place == PlaceSpec.Ring) BuildRing();
            else BuildOpen();
            return true;
        }

        private void Clear()
        {
            for (int i = _root.childCount - 1; i >= 0; i--) Destroy(_root.GetChild(i).gameObject);
            foreach (Object o in _owned) Destroy(o);
            _owned.Clear();
            _skyBall = null;
            _spec = null;
            Plants = null;
            if (Land != null) { Land.Deactivate(); Land = null; LandBodies.Clear(); }
        }

        private static void Destroy(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        private T Own<T>(T o) where T : Object { _owned.Add(o); return o; }

        // ---- the ring

        private void BuildRing()
        {
            const int red = 0xc8262c, blue = 0x2457c5; // render.js CORNER_COLORS
            RingPart[] parts = PlaceGeometry.RingParts(PlaceSpec.RingHalf, red, blue);
            Mesh box = Own(ViewerMeshes.Box()), post = Own(PlaceMeshes.Cylinder(12)), rope = Own(PlaceMeshes.Cylinder(8));
            Mesh disc = Own(PlaceMeshes.Disc(1f, 48)), plane = Own(PlaceMeshes.Plane(1f, 1f, 1f));
            foreach (RingPart p in parts)
            {
                Vector3 at = new Vector3((float)p.Px, (float)p.Py, -(float)p.Pz);
                // a metal post (metalness 0.6, roughness 0.35: no environment map in the classic look) is drawn a little darker (its lit diffuse share; the sheen the page gets from its light is not ported)
                Color32 colour = Rgb(p.Colour, 1f - 0.5f * (float)p.Metal);
                switch (p.Kind)
                {
                    case 0: Add(box, at, Quaternion.identity, new Vector3((float)p.Sx, (float)p.Sy, (float)p.Sz), colour, false, _instanced); break;
                    case 1:
                    {
                        // the axis the cylinder's y was turned to, mirrored
                        var axis = new Vector3((float)p.Ax, (float)p.Ay, -(float)p.Az);
                        Mesh mesh = p.Radius > 0.05f ? post : rope;
                        Add(mesh, at, Quaternion.FromToRotation(Vector3.up, axis), new Vector3((float)p.Radius, (float)p.Sy, (float)p.Radius), colour, p.Radius < 0.05, _instanced);
                        break;
                    }
                    case 2: Add(disc, at, Quaternion.identity, new Vector3((float)p.Radius, 1f, (float)p.Radius), colour, false, _instanced); break;
                    default: Add(plane, at, Quaternion.identity, new Vector3((float)p.Sx, 1f, (float)p.Sy), colour, false, _instanced); break;
                }
            }
        }

        // ---- the open field and Sarhu

        private void BuildOpen()
        {
            PlaceSpec s = _spec;
            // the sky: daySky, a ball of radius 52 (SphereGeometry(52, 32, 16)), the ball round the camera (the JS's is round the origin)
            if (!Official)
            {
                Texture2D skyTexture = Own(PlaceTextures.Sky(7));
                var ball = new GameObject("Sky");
                ball.transform.SetParent(_root, false);
                ball.AddComponent<MeshFilter>().sharedMesh = Own(PlaceMeshes.Sphere(PlaceTextures.SkyRadius, 32, 16, System.Math.PI, "HacsSky"));
                var skyMaterial = Own(new Material(_sky) { mainTexture = skyTexture });
                skyMaterial.SetColor(ColourId, new Color(1, 1, 1, (float)s.Light.SkyOpacity));
                var skyRenderer = ball.AddComponent<MeshRenderer>();
                skyRenderer.sharedMaterial = skyMaterial;
                skyRenderer.shadowCastingMode = ShadowCastingMode.Off;
                skyRenderer.receiveShadows = false;
                _skyBall = ball.transform;
            }

            // (the official look's ground is the land, L2's: made when the light is applied, from the air's sun; only the rail is built here)
            if (Official) { BuildRail(s); return; }

            // the ground: a plane lying in x and z, the painted speckle tiled `repeat` times across it
            Texture2D speckle = Own(PlaceTextures.Ground(s.GroundBase, s.Speckle, s.Strokes, s.Repeat, 11));
            var groundMaterial = Own(new Material(_ground) { mainTexture = speckle });
            Add(Own(PlaceMeshes.Plane((float)s.PlaneX, (float)s.PlaneZ, s.Repeat)), Vector3.zero, Quaternion.identity, Vector3.one, new Color32(255, 255, 255, 255), false, groundMaterial);
            if (s.TrackX > 0)
            {
                // the hoof-churned track: 0.35 opaque, 4 mm over the ground
                var track = Own(new Material(_overlay));
                Color32 c = Rgb(PlaceSpec.TrackColour, 1f);
                track.SetColor(ColourId, new Color(c.r / 255f, c.g / 255f, c.b / 255f, (float)PlaceSpec.TrackOpacity));
                Add(Own(PlaceMeshes.Plane((float)s.TrackX, (float)s.TrackZ, 1f)), new Vector3(0, 0.004f, 0), Quaternion.identity, Vector3.one, new Color32(255, 255, 255, 255), false, track);
            }

            // the far hills: half spheres squashed (SphereGeometry(r, 16, 8, 0, 2 PI, 0, PI / 2) scaled in y)
            Mesh hill = Own(PlaceMeshes.Sphere(1, 16, 8, System.Math.PI / 2, "HacsHill"));
            Color32 hillColour = Rgb(s.HillColour, 1f);
            for (int i = 0; i < s.Hills.Length; i += 5)
            {
                float r = (float)s.Hills[i + 3], sy = (float)s.Hills[i + 4];
                Add(hill, new Vector3((float)s.Hills[i], (float)s.Hills[i + 1], -(float)s.Hills[i + 2]), Quaternion.identity, new Vector3(r, r * sy, r), hillColour, false, _instanced);
            }
            if (s.HasRidge)
            {
                Mesh ridge = Own(PlaceMeshes.Sphere(1, 32, 10, System.Math.PI / 2, "HacsRidge"));
                Add(ridge, new Vector3((float)s.RidgePx, (float)s.RidgePy, -(float)s.RidgePz), Quaternion.identity, new Vector3((float)s.RidgeSx, (float)s.RidgeSy, (float)s.RidgeSz), Rgb(s.RidgeColour, 1f), false, _instanced);
            }

            // tufts of grass and stones about the field
            PlaceGeometry.Litter(s, out double[] tufts, out double[] stones);
            Add(Own(PlaceMeshes.Litter(tufts, false)), Vector3.zero, Quaternion.identity, Vector3.one, Rgb(s.TuftColour, 1f), false, _instanced);
            Add(Own(PlaceMeshes.Litter(stones, true)), Vector3.zero, Quaternion.identity, Vector3.one, Rgb(s.StoneColour, 1f), false, _instanced);

            BuildRail(s);
        }

        private void BuildRail(PlaceSpec s)
        {
            if (s.HasRail && !NoRail)
            {
                // weathered silver-grey oak (props/rural.js: its texture and the per-post tint are not ported: one grey)
                PlaceGeometry.Rail(s.HalfX, s.HalfZ, out RailPost[] posts, out RailStick[] sticks);
                Add(Own(PlaceMeshes.Rail(posts, sticks)), Vector3.zero, Quaternion.identity, Vector3.one, new Color32(150, 146, 138, 255), true, _instanced);
            }
        }

        private void Add(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, Color32 colour, bool casts, Material material)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(_root, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (material == _instanced)
            {
                _block.SetColor(ColourId, colour);
                renderer.SetPropertyBlock(_block);
            }
            renderer.shadowCastingMode = casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }

        /// <summary>A 0xRRGGBB colour times <paramref name="share"/>, as a Color32.</summary>
        public static Color32 Rgb(int hex, float share) =>
            new Color32((byte)(((hex >> 16) & 255) * share + 0.5f), (byte)(((hex >> 8) & 255) * share + 0.5f), (byte)((hex & 255) * share + 0.5f), 255);

        /// <summary>The sky ball goes with the camera (the JS's stays at the origin, where its camera orbits inside it).</summary>
        public void Follow(Vector3 camera)
        {
            if (_skyBall != null) _skyBall.position = camera;
        }

        // ---- the light (render.js createScene :113-150, lightPlace :404-429)

        /// <summary>
        /// Set the scene's light, fog and background for the place standing, on <paramref name="camera"/>: the hemisphere as trilight ambient, the key spot,
        /// the rim, the sun (the scene's own directional light), the linear fog. False (nothing set) when no place of this is standing.
        /// </summary>
        public bool ApplyLight(Camera camera, EnvRig rig = null)
        {
            LoadSteps.Drain(LightSteps(camera, rig));
            return Lit;
        }

        /// <summary>What the last <see cref="LightSteps"/> came to (ApplyLight's answer).</summary>
        public bool Lit { get; private set; }

        /// <summary>The same in steps (LoadSteps): the light, then the land and its plants.</summary>
        public System.Collections.IEnumerator LightSteps(Camera camera, EnvRig rig = null)
        {
            Lit = _spec != null;
            if (_spec == null) yield break;
            SaveSun();
            PlaceLight l = _spec.Light;
            Color Of(int hex, float k = 1f) => new Color(((hex >> 16) & 255) / 255f * k, ((hex >> 8) & 255) / 255f * k, (hex & 255) / 255f * k);
            camera.backgroundColor = Of(l.Background);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Of(l.Background);
            RenderSettings.fogStartDistance = (float)l.FogNear;
            RenderSettings.fogEndDistance = (float)l.FogFar;
            // the hemisphere light: sky colour above, ground colour below, the mean between (three's mix by the normal's y)
            const int sky = PlaceRig.HemiSky, ground = PlaceRig.HemiGround;
            float hemi = (float)l.Hemi;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Of(sky, hemi);
            RenderSettings.ambientGroundColor = Of(ground, hemi);
            RenderSettings.ambientEquatorColor = (RenderSettings.ambientSkyColor + RenderSettings.ambientGroundColor) * 0.5f;
            Env.AmbientReflection.Publish();
            // the key: SpotLight(colour, intensity, 20, 0.62, 0.45, 1.2) at (0.8, 7.5, 1.2) looking at the origin
            _key.enabled = true;
            _key.color = Of(l.Key);
            _key.intensity = (float)l.KeyIntensity * (l.KeyCasts ? SpotGain : 1f);
            _key.range = (float)PlaceRig.KeyDistance;
            _key.spotAngle = (float)PlaceRig.KeyAngle * 2f * Mathf.Rad2Deg;
            _key.transform.position = new Vector3((float)PlaceRig.KeyPosition[0], (float)PlaceRig.KeyPosition[1], -(float)PlaceRig.KeyPosition[2]);
            _key.transform.rotation = Quaternion.LookRotation(-_key.transform.position);
            _key.shadows = l.KeyCasts ? LightShadows.Soft : LightShadows.None;
            // the rim: DirectionalLight(0x6f8cff -> the place's, 0.35) at (-4, 3, -5)
            _rim.enabled = true;
            _rim.color = Of(l.Rim);
            _rim.intensity = (float)PlaceRig.RimIntensity;
            _rim.shadows = LightShadows.None;
            _rim.transform.rotation = Quaternion.LookRotation(-new Vector3((float)PlaceRig.RimPosition[0], (float)PlaceRig.RimPosition[1], -(float)PlaceRig.RimPosition[2]));
            // the sun: DirectionalLight(0xfff0d6) at (6, 11, 4), its intensity the place's (0: off)
            if (_sun != null)
            {
                _sun.enabled = l.Sun > 0;
                _sun.color = Of(PlaceRig.SunColour);
                _sun.intensity = (float)l.Sun;
                _sun.shadows = LightShadows.Soft;
                _sun.transform.rotation = Quaternion.LookRotation(-new Vector3((float)PlaceRig.SunPosition[0], (float)PlaceRig.SunPosition[1], -(float)PlaceRig.SunPosition[2]));
            }
            // the official look: the place's air (the open air) or the hall's lamps over what the page's rig set (slice L1)
            if (rig != null)
            {
                using (LoadLap.Time("place lit: the air (EnvRig)"))
                {
                    // (12-20: a battle card on a place drawn here (the wood, the field) was lit by the place's own day: Shiroyama's 15-degree misty morning came out
                    // as the wood's 31-degree day, its haze the wood's clear air under the level's thick fog colour; the staged places (PlaceStage) took the level's)
                    (EnvWeather weather, string variant) = WeatherOf != null ? WeatherOf(_spec.Place) : default;
                    rig.Apply(_spec.Place, camera, _sun, weather, variant, AirOf?.Invoke(_spec.Place));
                }
                yield return "place lit: the air";
                if (rig.OpenAir) yield return LandSteps(rig);
                _rim.enabled = false;
                if (rig.OpenAir) _key.enabled = false;
                else _key.intensity *= rig.HallKeyGain;
            }
        }

        /// <summary>The land of the place standing, made once for the floor and the air's sun (L2): hands its near map to the shared globals.</summary>
        private System.Collections.IEnumerator LandSteps(EnvRig rig)
        {
            if (LandPlaces.Find(_spec.Place) == null) yield break;
            // (the land's shader first: a look with none, the showcase's before its land is ported, draws neither land nor plants)
            Shader landShader = ShaderLookup.Find("Hacs/Land");
            if (landShader == null) yield break;
            double[] sun = rig.Air.Sun;
            string key = _spec.Place + "|" + _spec.HalfX + "|" + _spec.HalfZ + "|" + sun[0] + "|" + sun[1] + "|" + sun[2] + (NoPlants ? "|bare" : "");
            // (index.js envFillSteps: the footprints, the planting for the day's sun, then the near map with the planted shadows, once: the place's one land)
            PlantScene plants = null;
            if (!NoPlants && PlantScene.Has(_spec.Place) && !_planted.TryGetValue(key, out plants))
            {
                long lap = LoadLap.Now;
                yield return PlantScene.BuildSteps(_spec, sun, made => plants = made);
                LoadLap.Add("place lit: plants planted (PlantScene)", lap);
                _planted[key] = plants;
                yield return "place lit: plants planted";
            }
            if (!_lands.TryGetValue(key, out LandView land))
            {
                long lap = LoadLap.Now;
                var making = new LandView.Making(_spec.Place, LieArena.Of(_spec.HalfX, _spec.HalfZ), sun, plants?.Shadows, plants?.Footprints);
                yield return making.Work;
                land = new LandView(making, landShader, _root.parent);
                LoadLap.Add("place lit: land built (LandView)", lap);
                _lands[key] = land;
                yield return "place lit: land built";
            }
            Land = land;
            Plants = plants;
            using (LoadLap.Time("place lit: land activated")) land.Activate();
        }

        /// <summary>Hand the light back as the scene had it (the fights drawn from their features, as G1 lit them).</summary>
        public void ResetLight()
        {
            _key.enabled = false;
            _rim.enabled = false;
            RenderSettings.fog = false;
            if (_sun != null && _sunSaved)
            {
                _sun.enabled = true;
                _sun.color = _sunColour;
                _sun.intensity = _sunIntensity;
                _sun.transform.rotation = _sunRotation;
                _sun.shadows = _sunShadows;
            }
        }

        private void SaveSun()
        {
            if (_sunSaved) return;
            _sun = RenderSettings.sun;
            if (_sun == null) return;
            _sunSaved = true;
            _sunColour = _sun.color;
            _sunIntensity = _sun.intensity;
            _sunRotation = _sun.transform.rotation;
            _sunShadows = _sun.shadows;
        }
    }
}
