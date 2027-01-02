using System;
using System.Collections.Generic;
using Hacs.Viewer.Env;
using Hacs.Viewer.Showcase.Fx;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A coast's sea (12-22): one level sheet at the coast's own level out to the horizon, on the landscape's water shader, so it is clear over the shelving shore, green and then blue
    /// over the deep, and has no edge of its own where it meets the ground (the bed is the Terrain's: CoastGround).
    /// (final) The shader's sea (Water.shader _SEA): its chop, whitecaps, shore lace and glitter by the weather's wind, so a calm and a storm are one sea (<see cref="WindOf"/>); a
    /// bed under the far water, past the Terrain's end, so the far sea has a depth behind it as the land has (the aerial perspective took it for sky and washed it white); and
    /// in a storm the swell bursting on the shore's rocks in spray (one pooled Particle System).
    /// </summary>
    public sealed class PlaceSea : IDisposable
    {
        /// <summary>The Mediterranean's water, a sand coast's, the North Sea's. Second values (final, before Unity's eye): judged in the slot.</summary>
        public static readonly PlaceLandscapeStage.WaterLook Blue = new PlaceLandscapeStage.WaterLook
        {
            Sea = true, Shallow = new Color(0.07f, 0.26f, 0.25f), Deep = new Color(0.006f, 0.055f, 0.14f), DeepAt = 3.2f, Clear = 2.2f, Shore = 0.12f, MinAlpha = 0.3f, Ripple = 0.8f, RippleScale = 3.6f, Rough = 0.1f, Glitter = 1.6f,
            SkyGain = 1f, Reflect = 0.75f, SeaRough = 2.8f, Surf = 0.45f, SeaSky = 0.55f,
        };
        public static readonly PlaceLandscapeStage.WaterLook Sand = new PlaceLandscapeStage.WaterLook
        {
            // (pass 2: the far water mirrored the horizon's pale haze and Zeelandia's ships hung over it as over a sea lying lower: the far facets look higher (SeaRough) and mirror less, the deep bluer)
            Sea = true, Shallow = new Color(0.17f, 0.28f, 0.22f), Deep = new Color(0.01f, 0.065f, 0.125f), DeepAt = 2.6f, Clear = 1.4f, Shore = 0.08f, MinAlpha = 0.3f, Ripple = 0.7f, RippleScale = 4.2f, Rough = 0.12f, Glitter = 1.3f,
            SkyGain = 1f, Reflect = 0.6f, SeaRough = 3.6f, Surf = 0.45f, SeaSky = 0.55f,
        };
        public static readonly PlaceLandscapeStage.WaterLook North = new PlaceLandscapeStage.WaterLook
        {
            Sea = true, Shallow = new Color(0.022f, 0.045f, 0.05f), Deep = new Color(0.005f, 0.015f, 0.022f), DeepAt = 2.5f, Clear = 0.6f, Shore = 0.15f, MinAlpha = 0.4f, Ripple = 0.8f, RippleScale = 6f, Rough = 0.14f,
            SkyGain = 1f, Reflect = 0.8f, SeaRough = 2.8f, Surf = 0.7f, SeaSky = 0.35f, WindLeast = 0.6f, Glitter = 0.5f,
            // (2027: a winter night's foam is grey, torn and full of sand and water; at the blue seas' white it lay on the dark like a lit lamp)
            Foam = new Color(0.1f, 0.112f, 0.118f),
        };

        /// <summary>The sea's wind asked outright (0 calm .. 1 storm; a knob); under 0: the weather's (<see cref="WindOf"/>).</summary>
        public static float Wind = -1f;
        /// <summary>The weather's wind times this, and the way it blows (Unity x, z).</summary>
        public static float WindGain = 1f, WayX = -0.55f, WayZ = -0.83f;
        /// <summary>A storm's strength now with its lulls and squalls (0..1, Places.StormCourse.Strength, set by whoever runs the storm); under 0: no storm, the
        /// weather's even wind. The sea has <see cref="SquallLeast"/> of the weather's wind in a dead lull and all of it in a squall, and follows over
        /// <see cref="SquallSeconds"/> (a sea does not drop with the gust). By eye, unseen.</summary>
        public static float Squall = -1f, SquallLeast = 0.55f, SquallSeconds = 5f;
        private float _squall = -1f;
        /// <summary>The spray: the wind it starts at, bursts a second at a full storm, how high it is thrown (m/s), its size (m), its light (the foam's white times this), on or off.</summary>
        public static float SprayFrom = 0.4f, SprayRate = 2.6f, SprayUp = 9f, SpraySize = 1.3f, SprayLight = 1f, SprayNear = 75f;
        public static bool Spray = true;
        /// <summary>The breakers (Fx.SeaMap, HacsFoam.hlsl): long crests that rise with the floor, break where they are too tall for their water and leave foam
        /// that ages; off: the sea as it was, the shore's swash by its own clock. The map's size (m) and points a side; how far from the place's middle
        /// the sheet's corners stand <see cref="FineStep"/> m apart, so the sheet itself rises with a crest there. By eye, unseen.</summary>
        public static bool Breakers = true;

        /// <summary>
        /// The water's or the shore's shader ("Hacs/Showcase/Water", "Hacs/Showcase/Shore"): the one with the breakers, or with <see cref="Breakers"/> off, or where that one does not
        /// run here, the one from before them, kept whole beside it ("...Plain"). The way back is the switch. (That a shader with an error reads as not supported is unchecked.)
        /// </summary>
        public static Shader Surface(string name)
        {
            Shader made = Breakers ? Shader.Find(name) : null;
            if (made != null && made.isSupported) return made;
            Shader plain = Shader.Find(name + "Plain");
            if (Breakers && plain != null) Debug.LogWarning("[places] " + name + " does not run here: the one from before the breakers is drawn");
            return plain != null ? plain : made != null ? made : Shader.Find(name);
        }
        public static float MapSize = 768f, Fine = 160f, FineStep = 2f;
        public static int MapPoints = 256;
        /// <summary>The same for a story's own rock, which stands off the place's middle: its foot lies within this of it, and its waves are seen there.</summary>
        public static float StoryFine = 280f, StoryFineStep = 2.5f;

        /// <summary>
        /// The sea's wind (0 calm .. 1 storm) under a weather: from its wind and gusts and the gloom of its sky. A clear day 0.07, a fair one 0.18, an overcast 0.4, the storm breaking
        /// (heavy) 0.7, a rainstorm 1. Pure.
        /// </summary>
        public static float WindOf(EnvWeather weather)
        {
            if (weather == null) return 0.1f;
            double w = (weather.Wind - 0.9) / 1.4 + weather.Gust * 1.5 + weather.Gloom * 0.3;
            return (float)Math.Max(0, Math.Min(1, w));
        }

        private GameObject _root;
        private Material _material, _bedMaterial, _sprayMaterial;
        private Mesh _mesh, _bedMesh;
        private Texture2D _mapTexture;
        private SeaMap _map;
        private ParticleSystem _spray, _wash;
        // (the water against the shore: the swash, its foam and the wet line; the waves that strike the rocks are its waves)
        private PlaceShore _shore;
        private float _still;
        private readonly System.Collections.Generic.List<Vector4> _due = new System.Collections.Generic.List<Vector4>();   // (a burst to come: where, and when in w)
        private readonly System.Collections.Generic.List<Vector3> _ways = new System.Collections.Generic.List<Vector3>();   // (and the way its wave goes: inland)
        private string _key;
        private float _least, _wind, _sprayOwed, _last = -1f;
        private int _frame = -1, _seed = 1;
        private readonly List<Vector3> _rocks = new List<Vector3>();
        private static readonly int WindId = Shader.PropertyToID("_SeaWind"), WayId = Shader.PropertyToID("_SeaWay"), RainId = Shader.PropertyToID("_HacsRain");
        private static readonly int MapId = Shader.PropertyToID("_SeaMap"), MapAtId = Shader.PropertyToID("_SeaMapAt"), ClockId = Shader.PropertyToID("_SeaClock"), DeckId = Shader.PropertyToID("uHacsSkyDeck"), CloudId = Shader.PropertyToID("uEnvCloudDark"), FineId = Shader.PropertyToID("_SeaFine"), BedId = Shader.PropertyToID("_SeaBed"), RiseId = Shader.PropertyToID("_SeaMapRise");

        /// <summary>The sea that stands now, or null.</summary>
        public static PlaceSea Current { get; private set; }

        private float _rise, _mapRise;
        private CoastPlace _coast;
        private Func<double, double, double> _floor;
        /// <summary>How far (m) a tide moves before its map is made again (its depths follow the tide at once; the crests' ways only then).</summary>
        private const float Remake = 1.7f;
        /// <summary>How far its surface stands over the level its coast was made for (m): a story's tide. 0 anywhere else.</summary>
        public float Rise
        {
            get => _rise;
            set
            {
                if (_root == null || Mathf.Abs(value - _rise) < 0.002f) return;
                _rise = value;
                _root.transform.localPosition = new Vector3(0f, value, 0f);
            }
        }

        public static PlaceSea Stand(CoastPlace coast, Transform parent)
        {
            PlaceLandscapeStage.WaterLook look = coast.What == CoastPlace.Plan.Dunnottar ? North : coast.Coast.Shore == CoastGround.Kind.Sand ? Sand : Blue;
            Material material = PlaceLandscapeStage.MakeWater(look);
            if (material == null) return null;
            const float reach = 4000f;
            const int cells = 40;
            var sea = new PlaceSea { _material = material, _key = coast.Key, _least = look.WindLeast, _wind = look.WindLeast };
            // (in cells, finer toward the middle, so the fog and the sun's glint are carried by near corners; with breakers the middle in corners 2 m apart,
            // which the shader lifts with the crests, and the bed under it on the coarse sheet as before)
            float At(int i) { float t = 2f * i / cells - 1f; return Mathf.Sign(t) * t * t * reach; }
            var coarse = new List<float>();
            for (int i = 0; i <= cells; i++) coarse.Add(At(i));
            float fine = StoryFloor != null ? StoryFine : Fine, step = StoryFloor != null ? StoryFineStep : FineStep;
            bool breakers = Breakers && fine > 0f && step > 0.2f;
            var lines = new List<float>();
            if (breakers)
            {
                foreach (float c in coarse) if (c < -fine - step) lines.Add(c);
                for (float c = -fine; c <= fine + 0.01f; c += step) lines.Add(c);
                foreach (float c in coarse) if (c > fine + step) lines.Add(c);
            }
            else lines = coarse;
            Mesh Sheet(List<float> at, string name)
            {
                int n = at.Count;
                var points = new Vector3[n * n];
                var normals = new Vector3[points.Length];
                var uv = new Vector2[points.Length];
                var triangles = new int[(n - 1) * (n - 1) * 6];
                for (int j = 0, k = 0; j < n; j++)
                    for (int i = 0; i < n; i++, k++) { points[k] = new Vector3(at[i], (float)coast.Coast.Sea, at[j]); normals[k] = Vector3.up; uv[k] = new Vector2(points[k].x / 8f, points[k].z / 8f); }
                for (int j = 0, k = 0; j < n - 1; j++)
                    for (int i = 0; i < n - 1; i++)
                    {
                        int a = j * n + i, b = a + n;
                        triangles[k++] = a; triangles[k++] = b; triangles[k++] = b + 1;
                        triangles[k++] = a; triangles[k++] = b + 1; triangles[k++] = a + 1;
                    }
                var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave, indexFormat = points.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, vertices = points, normals = normals, uv = uv, triangles = triangles };
                mesh.RecalculateBounds();
                // (the crests lift it: no corner is culled for standing above the still sheet)
                Bounds bounds = mesh.bounds;
                bounds.Expand(new Vector3(0f, 12f, 0f));
                mesh.bounds = bounds;
                mesh.RecalculateTangents();
                return mesh;
            }
            sea._mesh = Sheet(lines, "Place sea " + coast.Key);
            sea._bedMesh = breakers ? Sheet(coarse, "Place sea bed " + coast.Key) : sea._mesh;
            material.SetFloat(FineId, breakers ? fine : 0f);
            material.SetFloat(BedId, StoryFloor != null ? 1f : 0f);
            if (breakers) sea.MakeMap(coast);
            sea._root = new GameObject("Place sea " + coast.Key) { hideFlags = HideFlags.DontSave };
            sea._root.transform.SetParent(parent, false);
            sea._root.AddComponent<MeshFilter>().sharedMesh = sea._mesh;
            var renderer = sea._root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            if (look.Mirror > 0f) sea._root.AddComponent<WaterMirror>();
            sea.MakeBed(coast, look);
            sea.MakeSpray(coast, look);
            sea._still = (float)coast.Coast.Sea;
            sea._shore = PlaceShore.Stand(sea._root.transform, coast.Coast.Shore == CoastGround.Kind.Sand, look.Foam);
            RenderPipelineManager.beginCameraRendering += sea.Drive;
            Current = sea;
            return sea;
        }

        // (the sea as its waves find it, once: the floor's depth, a wave's time of travel to each point and the way it goes there, as a texture for the sheet and the shore)
        private void MakeMap(CoastPlace coast)
        {
            // (the map is read between its points: a float texture that filters, else a half float one (Apple's GPUs filter no 32-bit float; a half holds a wave's time to about
            // a twentieth of a second at 100 s, coarser than the float), else no breakers)
            TextureFormat format = SystemInfo.IsFormatSupported(GraphicsFormat.R32G32B32A32_SFloat, FormatUsage.Linear) ? TextureFormat.RGBAFloat
                : SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, FormatUsage.Linear) ? TextureFormat.RGBAHalf : TextureFormat.Alpha8;
            if (format == TextureFormat.Alpha8) { Debug.LogWarning("[places] no float texture that filters here: the sea has no breakers"); return; }
            int n = Mathf.Clamp(MapPoints, 32, 512);
            // (the water's level now: a story's tide stands over the level its plain coast was made for, and its floor is measured from the tide)
            double sea = coast.Coast.Sea + _rise;
            _coast = coast;
            _mapRise = _rise;
            _floor ??= StoryFloor;
            _map = new SeaMap(SeaMap.Depths(coast.GroundAt, _floor, sea), 0f, 0f, MapSize, n, WayX, WayZ);
            if (_mapTexture != null) UnityEngine.Object.DestroyImmediate(_mapTexture);
            var pixels = new Color[n * n];
            for (int k = 0; k < pixels.Length; k++) pixels[k] = new Color(_map.Time[k], _map.Depth[k], _map.RiseX[k], _map.RiseZ[k]);
            _mapTexture = new Texture2D(n, n, format, false, true) { name = "Place sea map " + coast.Key, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _mapTexture.SetPixels(pixels);
            _mapTexture.Apply(false, true);
        }

        // (the bed under the deep: the same sheet 7.4 m down, where CoastGround's own bed lies, opaque and dark, so the far water past the Terrain's end has a depth behind it)
        private void MakeBed(CoastPlace coast, PlaceLandscapeStage.WaterLook look)
        {
            // (the kit's own surface shader, which every player holds, as it holds every wall of the place and the water's own; a plain dark colour, no map)
            Shader surface = Shader.Find("Hacs/Showcase/Forest");
            if (surface == null) { Debug.LogWarning("[places] the sea's bed has no shader: the far water will stand before the sky"); return; }
            _bedMaterial = new Material(surface) { hideFlags = HideFlags.DontSave, name = "Place sea bed" };
            Color deep = (look.Deep * 0.6f).gamma;
            deep.a = 1f;
            _bedMaterial.SetColor("_Tint", deep); _bedMaterial.SetColor("_Tint2", deep);
            _bedMaterial.SetFloat("_Rough", 1f); _bedMaterial.SetFloat("_NormalScale", 0f);
            _bedMaterial.SetVector("_Wind", Vector4.zero);
            var bed = new GameObject("Place sea bed " + coast.Key) { hideFlags = HideFlags.DontSave };
            bed.transform.SetParent(_root.transform, false);
            bed.transform.localPosition = new Vector3(0f, -7.4f, 0f);
            bed.AddComponent<MeshFilter>().sharedMesh = _bedMesh;
            var renderer = bed.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _bedMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // (where the swell breaks: the mainland shore's own corners within 130 m of the fight, on a rock or a cliff shore; one system of soft white puffs, 500 at the most)
        private void MakeSpray(CoastPlace coast, PlaceLandscapeStage.WaterLook look)
        {
            if (coast.Coast.Shore == CoastGround.Kind.Sand) return;
            // (pass 3: the corners and the middles of the shore's sides, so a sea breaks along a length of rock and not at one point)
            double[][] shore = coast.Coast.Lands[0].Shore;
            for (int k = 0; k < shore.Length; k++)
            {
                double[] p = shore[k], q = shore[(k + 1) % shore.Length];
                if (p[0] * p[0] + p[1] * p[1] < 130.0 * 130.0) _rocks.Add(new Vector3((float)p[0], (float)coast.Coast.Sea, (float)p[1]));
                double mx = (p[0] + q[0]) / 2, mz = (p[1] + q[1]) / 2;
                if (mx * mx + mz * mz < 130.0 * 130.0 && (q[0] - p[0]) * (q[0] - p[0]) + (q[1] - p[1]) * (q[1] - p[1]) > 36) _rocks.Add(new Vector3((float)mx, (float)coast.Coast.Sea, (float)mz));
            }
            _foam = look.Foam;
            if (_rocks.Count > 0) MakeSpray();
        }

        /// <summary>Where a story's own rock meets its water (ScotsCrag.Waterline; Unity's world): the waves break there and not on the plain coast's corners. Null: the coast's.</summary>
        public static List<Vector3> StoryRocks;
        /// <summary>The height (m) of a story's own ground or sea floor at (Unity x, z), NaN past its place: the swell rises over its sands and breaks on its rock, not on the plain coast's. Null: the coast's. Read once, as the sea is stood.</summary>
        public static Func<double, double, double> StoryFloor;
        private List<Vector3> _given;
        private Color _foam;

        private void MakeSpray()
        {
            Color foam = _foam;
            _sprayMaterial = ImpactFx.ParticleMaterial(FxParts.Soft(64), false, new Color(foam.r, foam.g, foam.b, 1f), true);
            _spray = FxParts.Make(_root.transform, "Sea spray", _sprayMaterial, 800, 0.55f);
            // (pass 3: the foam left on the rock, sliding back to the sea: low, slow, weightless, long in fading)
            _wash = FxParts.Make(_root.transform, "Sea wash", _sprayMaterial, 300, 0f);
            FxParts.FadeOut(_wash, 0.15f);
            var grow = _spray.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f, 2.2f, 2.2f), new Keyframe(1f, 1f, 0.2f, 0.2f)));
            FxParts.FadeOut(_spray, 0.25f);
        }

        // (once a frame, before its first camera: the weather's wind to the water, the spray stepped)
        private void Drive(ScriptableRenderContext context, Camera camera)
        {
            if (_material == null || Time.frameCount == _frame) return;
            _frame = Time.frameCount;
            float now = Time.time, dt = _last < 0f ? 0f : Mathf.Clamp(now - _last, 0f, 0.1f);
            _last = now;
            float wind = Wind >= 0f ? Wind : WindOf(PlaceLookApplier.Resolve(_key)?.Data?.Weather) * WindGain;
            // (a storm's squalls: the sea rises with them and sinks in the lulls, slowly)
            if (Squall < 0f) _squall = -1f;
            else _squall = _squall < 0f ? Squall : Mathf.Lerp(_squall, Mathf.Clamp01(Squall), 1f - Mathf.Exp(-dt / Mathf.Max(0.1f, SquallSeconds)));
            if (Wind < 0f && _squall >= 0f) wind *= Mathf.Lerp(SquallLeast, 1f, _squall);
            if (Wind < 0f) wind = Mathf.Max(_least, wind);
            _wind = Mathf.Clamp01(wind);
            _material.SetFloat(WindId, _wind);
            _material.SetVector(WayId, new Vector4(WayX, WayZ, 0f, 0f));
            // (the still water where the sheet now lies: a tide that moves the sea moves the shore with it)
            float level = _still + (_root != null ? _root.transform.position.y : 0f);
            _shore?.Drive(level, _wind, Shader.GetGlobalFloat(RainId), dt, camera != null ? camera.transform.position : Vector3.zero);
            // (the breakers' clock is the shore's: the swash arrives with the crest)
            if (_map != null && Mathf.Abs(_rise - _mapRise) > Remake) MakeMap(_coast);
            Shader.SetGlobalFloat(RiseId, _map != null ? _rise - _mapRise : 0f);
            bool mapped = Breakers && _map != null && _mapTexture != null && _shore != null;
            if (mapped)
            {
                Shader.SetGlobalTexture(MapId, _mapTexture);
                Shader.SetGlobalVector(ClockId, new Vector4(_shore.Clock, ShoreRules.Period(_wind), SeaMap.Height(_wind), SeaMap.Spacing));
            }
            Shader.SetGlobalVector(MapAtId, mapped ? new Vector4(_map.CentreX, _map.CentreZ, 1f / _map.Size, 1f) : Vector4.zero);
            if (!ReferenceEquals(_given, StoryRocks))
            {
                _given = StoryRocks;
                if (StoryRocks != null) { _rocks.Clear(); _rocks.AddRange(StoryRocks); if (_spray == null && _rocks.Count > 0) MakeSpray(); }
            }
            if (_spray == null) return;
            float storm = Spray ? Mathf.Clamp01((_wind - SprayFrom) / Mathf.Max(0.01f, 1f - SprayFrom)) : 0f;
            if (storm > 0f && dt > 0f && camera != null && _shore != null && PlaceShore.On)
            {
                // a wave strikes a rock when its uprush is at its height there (the shore's own waves: the spray goes up where and when the swash arrives), the bigger waves only, more of them the harder it blows
                Vector3 eye = camera.transform.position;
                for (int k = 0; k < _rocks.Count; k++)
                {
                    Vector3 rock = _rocks[k];
                    if ((rock - eye).sqrMagnitude > 150f * 150f) continue;
                    // (with the breakers: when the crest comes to the rock)
                    float high;
                    if (mapped ? !_map.Arrives(_shore.Before, _shore.Clock, rock.x, rock.z, out high) : !ShoreRules.Peaks(_shore.Before, _shore.Clock, rock.x, rock.z, out high)) continue;
                    if (high < 1f - 0.5f * storm) continue;
                    Vector3 way = new Vector3(-rock.x, 0f, -rock.z).normalized;
                    if (mapped && _given != null)
                    {
                        // (a story's rock has faces on dry sand and in its own caves, and the place's middle is no way inland there: the wave's own way in, and water before it)
                        (float X, float Z) goes = _map.WayAt(rock.x, rock.z);
                        if (_map.DepthAt(rock.x - goes.X * 5f, rock.z - goes.Z * 5f) + _rise - _mapRise < 0.5f) continue;
                        way = new Vector3(goes.X, 0f, goes.Z);
                    }
                    Strike(new Vector3(rock.x, level, rock.z), way);
                }
            }
            else if (storm > 0f && dt > 0f && camera != null)
            {
                _sprayOwed += dt * SprayRate * (0.35f + 0.65f * storm);
                Vector3 eye = camera.transform.position;
                while (_sprayOwed >= 1f) { _sprayOwed -= 1f; Burst(eye, camera.transform.forward, storm); }
            }
            for (int k = _due.Count - 1; k >= 0; k--)
                if (_due[k].w <= now) { Vector4 d = _due[k]; Vector3 way = _ways[k]; _due.RemoveAt(k); _ways.RemoveAt(k); Throw(new Vector3(d.x, d.y, d.z), way, storm, 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(d.w * 37f))); }
            if (dt > 0f && _spray.particleCount > 0) _spray.Simulate(dt, false, false, false);
            if (dt > 0f && _wash != null && _wash.particleCount > 0) _wash.Simulate(dt, false, false, false);
        }

        // (a wave breaks on one of the rocks before the eye: a column thrown up and a little inland, opening as it rises, falling back as mist)
        private void Burst(Vector3 eye, Vector3 ahead, float storm)
        {
            var rng = new System.Random(_seed++ * 7919);
            float R() => (float)rng.NextDouble();
            Vector3 at = _rocks[rng.Next(_rocks.Count)];
            // (pass 2: no burst was seen in any still: one a second over all the shore within 150 m. Three in four break before the eye and within SprayNear of it)
            bool before = R() < 0.75f;
            for (int tries = 0; tries < 12 && ((at - eye).sqrMagnitude > (before ? SprayNear * SprayNear : 150f * 150f) || (before && Vector3.Dot(ahead, at - eye) < 0.5f * (at - eye).magnitude)); tries++) at = _rocks[rng.Next(_rocks.Count)];
            // (pass 3: one white column at one point was no breaking sea. A sea breaks along the rock: three to five bursts a few metres apart along the shore, each
            // in its own time over a second, the first the biggest)
            Vector3 along = new Vector3(at.z, 0f, -at.x).normalized;
            int bursts = 3 + rng.Next(3);
            float now = Time.time, side = R() < 0.5f ? -1f : 1f;
            for (int b = 0; b < bursts; b++)
            {
                Vector3 p = at + along * (side * b * (2.2f + 2.6f * R())) + new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 1.5f;
                _due.Add(new Vector4(p.x, p.y + _rise, p.z, now + b * (0.18f + 0.3f * R())));
                _ways.Add(new Vector3(-p.x, 0f, -p.z).normalized);
            }
        }

        // (a wave strikes the rock at a point: three to five bursts a few metres apart along the shore, each in its own time over a second)
        private void Strike(Vector3 at, Vector3 way)
        {
            var rng = new System.Random(_seed++ * 7919);
            float R() => (float)rng.NextDouble();
            Vector3 along = new Vector3(-way.z, 0f, way.x);
            int bursts = 3 + rng.Next(3);
            float now = Time.time, side = R() < 0.5f ? -1f : 1f;
            for (int b = 0; b < bursts; b++)
            {
                Vector3 p = at + along * (side * b * (2.2f + 2.6f * R())) + new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 1.5f;
                _due.Add(new Vector4(p.x, p.y, p.z, now + b * (0.18f + 0.3f * R())));
                _ways.Add(way);
            }
        }

        private static readonly Vector3[] Up = { Vector3.up };
        private static readonly Color[] Lit = new Color[1];

        // (one burst of a breaking sea: the column, then its foam left on the rock and sliding back)
        private void Throw(Vector3 at, Vector3 inland, float storm, float strength)
        {
            var rng = new System.Random(_seed++ * 104729);
            float R() => (float)rng.NextDouble();
            int puffs = (int)((14 + 12 * storm) * strength);
            float up = SprayUp * (0.6f + 0.6f * storm) * (0.7f + 0.6f * R()) * strength;
            // (it is lit by what lights the sea: by night it is a grey ghost, white for the moment of a flash)
            RenderSettings.ambientProbe.Evaluate(Up, Lit);
            float air = 0.2126f * Lit[0].r + 0.7152f * Lit[0].g + 0.0722f * Lit[0].b + (RenderSettings.sun != null ? 0.4f * RenderSettings.sun.intensity * RenderSettings.sun.color.grayscale : 0f);
            // (a story's night under its storm: what lights the sea's foam is the deck (HacsFoam.hlsl FoamLight), so it lights the spray)
            if (_given != null) { Vector4 deck = Shader.GetGlobalVector(DeckId), cloud = Shader.GetGlobalVector(CloudId); air = Mathf.Max(air, 0.85f * Mathf.Clamp01(deck.x) * deck.y * (0.2126f * cloud.x + 0.7152f * cloud.y + 0.0722f * cloud.z)); }
            float light = SprayLight * Mathf.Clamp(air / 0.45f, 0.06f, 1f);
            Color foam = new Color(light, light, light, 1f);
            for (int k = 0; k < puffs; k++)
            {
                float turn = R() * 6.2832f, wide = 0.4f + 1.6f * R(), rise = up * (0.35f + 0.65f * R());
                _spray.Emit(new ParticleSystem.EmitParams
                {
                    position = at + new Vector3((R() - 0.5f) * 2.4f, 0.2f + 0.5f * R(), (R() - 0.5f) * 2.4f),
                    velocity = new Vector3(Mathf.Cos(turn) * wide, rise, Mathf.Sin(turn) * wide) + inland * (1.2f * R()),
                    startLifetime = 0.9f + 1.3f * R(),
                    startSize = SpraySize * (0.5f + 1.1f * R()),
                    startColor = new Color(foam.r, foam.g, foam.b, 0.18f + 0.3f * R()),
                    rotation = R() * 360f,
                }, 1);
            }
            if (_wash == null) return;
            for (int k = 0; k < 5; k++)
                _wash.Emit(new ParticleSystem.EmitParams
                {
                    position = at + inland * (0.6f + 1.6f * R()) + new Vector3((R() - 0.5f) * 3f, 0.25f + 0.35f * R(), (R() - 0.5f) * 3f),
                    velocity = -inland * (0.5f + 0.7f * R()) + new Vector3(0f, -0.12f, 0f),
                    startLifetime = 1.8f + 1.6f * R(),
                    startSize = SpraySize * (1.4f + 1.2f * R()),
                    startColor = new Color(foam.r, foam.g, foam.b, 0.1f + 0.12f * R()),
                    rotation = R() * 360f,
                }, 1);
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Drive;
            if (ReferenceEquals(Current, this)) Current = null;
            _shore?.Dispose();
            _shore = null;
            Shader.SetGlobalVector(MapAtId, Vector4.zero);
            Shader.SetGlobalFloat(RiseId, 0f);
            if (_mapTexture != null) UnityEngine.Object.DestroyImmediate(_mapTexture);
            if (_bedMesh != null && _bedMesh != _mesh) UnityEngine.Object.DestroyImmediate(_bedMesh);
            _mapTexture = null; _bedMesh = null; _map = null;
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
            if (_mesh != null) UnityEngine.Object.DestroyImmediate(_mesh);
            if (_material != null) UnityEngine.Object.DestroyImmediate(_material);
            if (_bedMaterial != null) UnityEngine.Object.DestroyImmediate(_bedMaterial);
            if (_sprayMaterial != null) UnityEngine.Object.DestroyImmediate(_sprayMaterial);
            _root = null; _mesh = null; _material = null; _bedMaterial = null; _sprayMaterial = null; _spray = null;
        }
    }
}
