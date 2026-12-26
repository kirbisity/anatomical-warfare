using UnityEngine;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// Leaves falling and blowing, and motes in the sun (slice F2, the profile's <c>leaves</c> switch): what the page's drift puts in the air of a place
    /// (src/env/particles.js, its kinds' numbers in src/env/config.js ENV.particles, each place's `drift`), as Unity's own ParticleSystem lit per pixel
    /// through the sun's shadow cascades (<c>Shaders/Leaf.shader</c>): a leaf in a shaft is lit, and lit through like a lamp's shade toward the sun, one in a
    /// crown's shade is not; a mote is seen only in the sun. The page wraps its particles round the camera in a box; here the box stands over the fight and the
    /// camera both, its density the page's (count over the box's volume), and the particles live and fall as the page's do: carried by the wind (the env's
    /// <c>uEnvWind</c>, its way, speed) times the kind's <c>ride</c>, falling at its <c>fall</c> (0.8 to 1.2 of it), wandering about the path (the noise module,
    /// the kind's <c>wander</c>), a leaf tumbling about its own axis (the page's 1.5 to 4.5 rad/s, faster in faster air). Stepped by the fight's own time, as the dust is.
    /// Not carried: the page's litter (what lies on the ground until a gust lifts it: in the mist's light air it lies) and its gust curtains (<c>gusts</c>: snow's, not leaves').
    /// </summary>
    public sealed class ShowcaseLeaves
    {
        /// <summary>One kind of the page's drift (config.js ENV.particles): its box (m), count in that box, fall (m/s), ride (share of the wind), size (m), wander (m), largest over least.</summary>
        private struct Kind
        {
            public Vector3 Box; public int Count; public float Fall, Ride, Size, Wander, Sizes;
        }

        // config.js:741 and 743; the sizes, particles.js ENV_PARTICLE_DRAWN (leaves 2, motes 1)
        /// <summary>F5: the falling leaves' count times this (the motes are left as they are).</summary>
        public static float Gain = 1f;
        /// <summary>(12-26, The Last Night: leaves fell green through a burnt winter night) No leaf and no mote falls: a place's own night says so.</summary>
        public static bool None;
        /// <summary>
        /// (live9, a deliberate difference from the page) A mote fades in from <see cref="MoteNearFrom"/> to <see cref="MoteNearTo"/> m from the eye, and none is brighter
        /// than <see cref="MoteCap"/>: within a few metres of a close camera the page's motes drew as glowing green-yellow orbs (bloomed). At range they are as before.
        /// </summary>
        public static float MoteNearFrom = 2f, MoteNearTo = 4f, MoteCap = 0.25f;
        private static readonly Kind LeafKind = new Kind { Box = new Vector3(40, 12, 40), Count = 260, Fall = 0.9f, Ride = 0.9f, Size = 0.07f, Wander = 0.9f, Sizes = 2f };
        private static readonly Kind MoteKind = new Kind { Box = new Vector3(22, 7, 22), Count = 900, Fall = 0.02f, Ride = 1f, Size = 0.008f, Wander = 0.25f, Sizes = 1f };

        /// <summary>A place's drift: the share of each kind's count and its colours (config.js: field 1301, sengoku 1380). Other places: none.</summary>
        private static void DriftOf(string place, out float leaves, out Color[] leafColours, out float motes, out Color[] moteColours)
        {
            leaves = 0; motes = 0; leafColours = moteColours = new[] { Color.white };
            switch (place)
            {
                case "field":
                    motes = 0.4f; moteColours = new[] { Hex(0xe8e4d0) };
                    break;
                case "sengoku":
                    leaves = 1f; leafColours = new[] { Hex(0xa8642a), Hex(0xb8862e), Hex(0x8a3a22), Hex(0x6a5a2a) };
                    motes = 0.6f; moteColours = new[] { Hex(0xfff0c8) };
                    break;
            }
        }

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        private readonly GameObject _root;
        private readonly ParticleSystem _leaves, _motes;
        private readonly Material _leafMaterial, _moteMaterial;
        private readonly Mesh _quad;
        private float _lastTime = -1, _leafOwed, _moteOwed;
        private bool _filled;
        private string _place;
        private float _leafShare, _moteShare;
        private Color[] _leafColours, _moteColours;
        public bool On = true;
        public int Emitted;

        public ShowcaseLeaves(Transform parent, Shader shader)
        {
            _root = new GameObject("Showcase leaves") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            if (shader == null || !shader.isSupported) return;
            _quad = new Mesh { name = "leaf", hideFlags = HideFlags.DontSave };
            // a leaf a size long and 0.62 of it wide (the page's outline: particles.js STYLE 2), its normal +z
            _quad.vertices = new[] { new Vector3(-0.5f, -0.31f, 0), new Vector3(0.5f, -0.31f, 0), new Vector3(0.5f, 0.31f, 0), new Vector3(-0.5f, 0.31f, 0) };
            _quad.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _leafMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            _leafMaterial.SetFloat("_Through", 1.6f);   // particles.js ENV_PARTICLE_DRAWN.leaves.through
            _moteMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            _moteMaterial.EnableKeyword("_GLOW");
            _moteMaterial.SetFloat("_Glow", 1);
            _moteMaterial.SetFloat("_MoteSize", MoteKind.Size);
            _moteMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            _moteMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            _moteMaterial.SetFloat("_ZWrite", 0);
            _moteMaterial.renderQueue = 3100;
            _leaves = Make("leaves", _leafMaterial, true, LeafKind);
            _motes = Make("motes", _moteMaterial, false, MoteKind);
        }

        private ParticleSystem Make(string name, Material material, bool leaf, Kind kind)
        {
            var o = new GameObject(name) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_root.transform, false);
            var system = o.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.maxParticles = leaf ? 6000 : 12000;
            main.gravityModifier = 0f;
            main.startRotation3D = leaf;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            // straying about the path (the page's stray: sines of about a radian a second, `wander` m across)
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = kind.Wander * 0.7f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.25f;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            // come in and go out over the first and last tenth of a life (the page fades at its box's faces)
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.1f, 1), new Keyframe(0.9f, 1), new Keyframe(1, 0)));
            if (leaf)
            {
                var spin = system.rotationOverLifetime;
                spin.enabled = true;
                spin.separateAxes = true;
                spin.x = new ParticleSystem.MinMaxCurve(-4.5f, 4.5f);
                spin.y = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
                spin.z = new ParticleSystem.MinMaxCurve(-4.5f, 4.5f);
            }
            var renderer = o.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            if (leaf)
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = _quad;
                renderer.alignment = ParticleSystemRenderSpace.World;
            }
            else
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                // (nothing drawn thinner than a pixel and a bit: the page's `least`)
                renderer.minParticleSize = 0.0014f;
            }
            return system;
        }

        public void Clear()
        {
            _leaves?.Clear(true);
            _motes?.Clear(true);
            _lastTime = -1;
            _filled = false;
            _leafOwed = _moteOwed = 0;
        }

        public void Destroy()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            if (_leafMaterial != null) Object.DestroyImmediate(_leafMaterial);
            if (_moteMaterial != null) Object.DestroyImmediate(_moteMaterial);
            if (_quad != null) Object.DestroyImmediate(_quad);
        }

        /// <summary>A frame has been drawn: fill the box over the fight and the camera at the place's density, then step the systems by the fight's time since the last.</summary>
        public void Update(BattleViewer v, Camera camera, System.Func<Vector3, float> groundAt)
        {
            if (_leaves == null) return;
            string place = v.Source?.Arena?.Place ?? "";
            if (place != _place)
            {
                _place = place;
                DriftOf(place, out _leafShare, out _leafColours, out _moteShare, out _moteColours);
                Clear();
            }
            bool any = On && !None && (_leafShare > 0 || _moteShare > 0);
            _root.SetActive(any);
            if (!any) return;
            FrameBuffer frame = v.Drawn;
            if (frame == null || camera == null) return;
            float now = v.Playback.Time;
            float dt = _lastTime < 0 ? 0 : now - _lastTime;
            if (dt < 0 || dt > 0.5f) { dt = 0; _filled = false; }
            _lastTime = now;

            Vector3 centre = Vector3.zero; int up = 0;
            for (int i = 0; i < frame.FighterCount; i++)
                if (FrameFlags.State(frame.Flags[i]) != FrameFlags.Out) { centre += frame.Particle(i, P.Pelvis); up++; }
            if (up > 0) centre /= up;
            centre.y = groundAt(centre);
            // the wind: the env's way (the JS's x, z: the z mirrored here) and speed
            Vector4 w = Shader.GetGlobalVector(Hacs.Viewer.Env.EnvGlobals.Wind);
            Vector3 wind = new Vector3(w.x, 0, -w.y) * w.z;

            _moteMaterial.SetVector("_MoteNear", new Vector4(MoteNearFrom, Mathf.Max(MoteNearTo, MoteNearFrom + 0.01f), 0, 0));
            _moteMaterial.SetFloat("_MoteCap", MoteCap);
            Step(_leaves, LeafKind, _leafShare, _leafColours, centre, camera, wind, dt, ref _leafOwed, true);
            Step(_motes, MoteKind, _moteShare, _moteColours, centre, camera, wind, dt, ref _moteOwed, false);
            _filled = true;
            if (dt > 0)
            {
                _leaves.Simulate(dt, true, false, false);
                _motes.Simulate(dt, true, false, false);
            }
        }

        private void Step(ParticleSystem system, Kind kind, float share, Color[] colours, Vector3 fight, Camera camera, Vector3 wind, float dt, ref float owed, bool leaf)
        {
            system.gameObject.SetActive(share > 0);
            if (share <= 0) return;
            // the box: over the fight and reaching the camera, at least the page's own; the page's density in it
            Vector3 eye = camera.transform.position;
            Vector3 mid = (new Vector3(eye.x, fight.y, eye.z) + fight) * 0.5f;
            float across = Mathf.Max(kind.Box.x, new Vector2(eye.x - fight.x, eye.z - fight.z).magnitude + kind.Box.x * 0.5f);
            Vector3 box = new Vector3(across, kind.Box.y, across);
            // (F5: the flagship's wood sheds more than the page's place: the profile's LeafGain)
            float density = kind.Count * share * (kind.Size > 0.03f ? Gain : 1f) / (kind.Box.x * kind.Box.y * kind.Box.z);
            float volume = box.x * box.y * box.z;
            // a life: as long as it takes to fall through the box, 4 to 14 s
            float life = Mathf.Clamp(kind.Box.y / Mathf.Max(kind.Fall, 0.05f), 4f, 14f);
            int n;
            if (!_filled) n = Mathf.RoundToInt(density * volume);
            else
            {
                owed += density * volume / life * dt;
                n = Mathf.FloorToInt(owed);
                owed -= n;
            }
            n = Mathf.Min(n, system.main.maxParticles - system.particleCount);
            var p = new ParticleSystem.EmitParams();
            for (int k = 0; k < n; k++)
            {
                float r = Random.value, r2 = Random.value, r3 = Random.value;
                Vector3 at = mid + new Vector3((Random.value - 0.5f) * box.x, Random.value * box.y - 0.4f, (Random.value - 0.5f) * box.z);
                float fall = kind.Fall * (0.8f + 0.4f * r2);
                // (it lives until it reaches the ground, or its life)
                float height = Mathf.Max(0.05f, at.y - fight.y);
                float lived = Mathf.Min(life * (0.6f + 0.4f * r), height / Mathf.Max(fall, 1e-3f) + 0.3f);
                p.position = at;
                p.velocity = wind * kind.Ride + Vector3.down * fall;
                // (few large pieces, many small: the size about its mean, by a seed squared: the page's)
                p.startSize = kind.Size * Mathf.Lerp(1f, kind.Sizes, r3 * r3) * 2f / (1f + kind.Sizes * 0.5f + 0.5f);
                Color c = colours[Mathf.Min(colours.Length - 1, (int)(r3 * colours.Length))];
                c.a = r;   // (the twinkle's seed)
                p.startColor = c;
                p.startLifetime = Mathf.Max(0.5f, lived);
                if (leaf) p.rotation3D = new Vector3(Random.value * 360f, Random.value * 360f, Random.value * 360f);
                system.Emit(p, 1);
                Emitted++;
            }
            if (leaf)
            {
                // tumbling faster in faster air (the page's spin x (0.5 + 0.2 x the wind))
                var spin = system.rotationOverLifetime;
                float faster = 0.5f + 0.2f * wind.magnitude;
                spin.x = new ParticleSystem.MinMaxCurve(-4.5f * faster, 4.5f * faster);
                spin.z = new ParticleSystem.MinMaxCurve(-4.5f * faster, 4.5f * faster);
            }
        }
    }
}
