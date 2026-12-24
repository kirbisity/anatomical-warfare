using System.Collections.Generic;
using UnityEngine;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// Dust kicked up under the feet of the men and the hooves of the horses that are moving on the ground (Unity's own ParticleSystem, drawn with URP's particle
    /// shader; no package). Each frame the viewer draws, a foot or hoof that is down (within a hand of the ground) and has moved since the last frame drawn (the next
    /// frame or two on, not a seek) puffs out a few particles in the ground's colour; the system is stepped by the frame's own time, so a still captured after a run of frames
    /// shows what the run raised. The only inputs are the frame's own foot particles (<c>P.LFoot</c>, <c>P.RFoot</c>) and the horses' hoof positions.
    /// </summary>
    public sealed class ShowcaseDust
    {
        private readonly GameObject _object;
        private readonly ParticleSystem _system;
        private readonly Material _material;
        private readonly Texture2D _puff;
        private readonly Dictionary<int, Vector3> _last = new Dictionary<int, Vector3>();
        private int _lastFrame = int.MinValue;
        private readonly float[] _legs = new float[12 * 3];
        /// <summary>Slice FX-A: set while ImpactFx draws the ground's dust (grounddust.js's rule): these first puffs stand down.</summary>
        public static bool Superseded;
        public bool On = true;
        public Color Colour = new Color(0.66f, 0.58f, 0.44f, 0.5f);
        public int Emitted;

        public ShowcaseDust(Transform parent)
        {
            _object = new GameObject("Showcase dust") { hideFlags = HideFlags.DontSave };
            _object.transform.SetParent(parent, false);
            _system = _object.AddComponent<ParticleSystem>();
            _system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.startSpeed = 0f;
            main.maxParticles = 3000;
            main.gravityModifier = -0.02f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var emission = _system.emission;
            emission.enabled = false;
            var shape = _system.shape;
            shape.enabled = false;
            var size = _system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(0.25f, 1.1f), new Keyframe(1, 2.2f)));
            var colour = _system.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0.45f, 0.5f), new GradientAlphaKey(0, 1) });
            colour.color = fade;
            var noise = _system.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.6f;

            // a soft round puff
            _puff = new Texture2D(64, 64, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f)) / 32f;
                    float a = Mathf.Clamp01(1f - d);
                    _puff.SetPixel(x, y, new Color(1, 1, 1, a * a * (3 - 2 * a)));
                }
            _puff.Apply();
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            _material = new Material(shader) { hideFlags = HideFlags.DontSave };
            _material.SetFloat("_Surface", 1);
            _material.SetFloat("_Blend", 0);
            _material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            _material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _material.SetFloat("_ZWrite", 0);
            _material.SetOverrideTag("RenderType", "Transparent");
            // (final: faded where it meets a body or the ground: a puff behind a rider cut a bright hard outline round him)
            global::Hacs.Viewer.Showcase.Fx.GunSmoke.Soft(_material, 0f, 0.9f);
            _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _material.renderQueue = 3000;
            _material.SetTexture("_BaseMap", _puff);
            _material.SetColor("_BaseColor", Color.white);
            var renderer = _object.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            MakeSeeds();
        }

        public void Clear()
        {
            _system.Clear(true);
            _seeds?.Clear(true);
            _last.Clear();
            _lastFrame = int.MinValue;
            _lastTime = -1;
        }

        public void Destroy()
        {
            if (_seeds != null) Object.DestroyImmediate(_seeds.gameObject);
            if (_seedMaterial != null) Object.DestroyImmediate(_seedMaterial);
            if (_object != null) Object.DestroyImmediate(_object);
            if (_material != null) Object.DestroyImmediate(_material);
            if (_puff != null) Object.DestroyImmediate(_puff);
        }

        /// <summary>(final) The kicked dust's own light: the sun's share that a thin cloud scatters to the eye and the sky's (the puffs are unlit: drawn in their
        /// albedo they glowed over a ground lit a fifth as bright, yellow orbs at the steppe's exposure, and stood white at night).</summary>
        public static float SunShare = 0.5f, SkyShare = 1f;
        /// <summary>(final) The light on the dust (linear; the director's, each frame: <see cref="LightOf"/>).</summary>
        public Color Light = Color.white;
        /// <summary>(final) How loose the ground is (0: none kicked up; ImpactRules.LooseOf, or a place's own kicked stuff: snow's powder).</summary>
        public float Amount = 1f;
        /// <summary>(final) The men whose feet another effect reads (ImpactFx's plan: the two and the nearest to them); the rest are read here.</summary>
        public System.Func<int, bool> ReadElsewhere;
        /// <summary>(final) A hoof's cloud: puffs a touchdown at a gallop, their size (m, young), life (s) and thickness over the colour's; how far from the eye a horse or man is still read (m).</summary>
        public static float HoofPuffs = 6f, HoofSize = 1.5f, HoofLife = 3.6f, HoofThick = 0.55f, FootThick = 0.6f, Reach = 160f;

        /// <summary>(final) The light a thin low cloud of dust throws back: the sky's from above and a share of the sun's (linear).</summary>
        public static Color LightOf()
        {
            var up = new[] { Vector3.up };
            var sky = new Color[1];
            RenderSettings.ambientProbe.Evaluate(up, sky);
            // (desert 4: the sky's light on dust as its brightness, half its colour: under a blue dome the ground's tan dust drew yellow-green)
            float grey = sky[0].r * 0.3f + sky[0].g * 0.55f + sky[0].b * 0.15f;
            Color light = Color.Lerp(sky[0], new Color(grey, grey, grey, 1f), 0.6f) * (RenderSettings.ambientIntensity * SkyShare);
            Light sun = RenderSettings.sun;
            if (sun != null && sun.isActiveAndEnabled) light += sun.color.linear * (sun.intensity * SunShare);
            light.a = 1f;
            return light;
        }

        /// <summary><paramref name="albedo"/> (sRGB, its alpha the thickness) under the dust's light, as a particle's colour.</summary>
        public Color Shade(Color albedo)
        {
            Color lit = albedo.linear * Light;
            float most = Mathf.Max(lit.r, Mathf.Max(lit.g, lit.b));
            if (most > 1f) lit /= most;
            lit = lit.gamma;
            lit.a = albedo.a;
            return lit;
        }

        /// <summary>The dust's colour as it is drawn: <see cref="Colour"/> under its light.</summary>
        public Color Lit => Shade(Colour);

        /// <summary>A frame has been drawn: puff dust where a foot or hoof comes down moving, then step the system by the fight's time since the last (a slowed playhead steps it slowly).
        /// (final) While ImpactFx draws the ground's dust for the men it reads (<see cref="Superseded"/>), the horses' hooves and the other men's feet are still read here: one
        /// look (<see cref="Colour"/>, <see cref="Light"/>) for both.</summary>
        public void Update(BattleViewer v)
        {
            bool rest = Superseded;
            _object.SetActive(On && (!rest || Amount > 0.02f));
            if (_seeds != null) _seeds.gameObject.SetActive(On && Seeds && !rest);
            if (!On || (rest && Amount <= 0.02f)) return;
            FrameBuffer frame = v.Drawn;
            IFrameSource source = v.Source;
            if (frame == null || source == null) return;
            int advance = frame.Frame - _lastFrame;
            float now = v.Playback.Time;
            float dt = _lastTime < 0 ? 0 : now - _lastTime;
            if (advance < 0 || advance > 12) { _last.Clear(); advance = 0; dt = 0; }
            if (dt < 0 || dt > 0.5f) dt = 0;
            _lastTime = now;
            _lastFrame = frame.Frame;
            Camera camera = v.ViewCamera;
            Vector3 eye = camera != null ? camera.transform.position : Vector3.zero;
            float span = advance > 0 && source.FrameSeconds > 0 ? advance * source.FrameSeconds : 0f;
            Color lit = Lit;
            for (int i = 0; i < frame.FighterCount; i++)
            {
                if (FrameFlags.State(frame.Flags[i]) == FrameFlags.Out) continue;
                if (camera != null && (frame.Particle(i, P.Pelvis) - eye).sqrMagnitude > Reach * Reach) continue;
                if (FrameFlags.Mounted(frame.Flags[i]))
                {
                    HorseInfo horse = source.Fighter(i).Horse;
                    if (horse == null || frame.Horse == null) continue;
                    int legs = frame.HorseOffset[i] + horse.Capsules * 6;
                    // (a horse's dust is by its pace, not by a footfall caught between two frames: at a low frame rate a gallop's hoof is down and up again
                    // between two drawn frames and nothing was raised. Each hoof near the ground of a moving horse throws puffs at a rate by its speed)
                    Vector3 seat = frame.Particle(i, P.Pelvis);
                    float pace = 0f;
                    Vector3 way = Vector3.zero;
                    if (_last.TryGetValue(i * 8 + 2, out Vector3 was) && dt > 0f)
                    {
                        way = new Vector3(seat.x - was.x, 0f, seat.z - was.z) / dt;
                        pace = way.magnitude;
                    }
                    _last[i * 8 + 2] = seat;
                    if (pace < 1.5f || pace > 30f) continue;
                    for (int leg = 0; leg < 4; leg++)
                    {
                        int at = legs + (leg * 3 + 2) * 3;   // root, knee, hoof of a leg: nine floats
                        Hoof(new Vector3(frame.Horse[at], frame.Horse[at + 1], frame.Horse[at + 2]), way, pace, dt, lit);
                    }
                }
                else if (!rest || ReadElsewhere == null || !ReadElsewhere(i))
                {
                    Step(i * 8, frame.Particle(i, P.LFoot), span, false, lit, rest);
                    Step(i * 8 + 1, frame.Particle(i, P.RFoot), span, false, lit, rest);
                }
            }
            if (dt > 0)
            {
                _system.Simulate(dt, true, false, false);
                if (_seeds != null && Seeds && !rest) _seeds.Simulate(dt, true, false, false);
            }
        }

        private void Hoof(Vector3 at, Vector3 way, float pace, float dt, Color lit)
        {
            float floor = ShowcaseDirector.GroundAt(at);
            if (at.y - floor > 0.22f) return;
            float hard = Mathf.Clamp01(pace / 5f);
            if (Random.value > HoofPuffs * pace * dt * 0.2f) return;
            Color c = lit;
            c.a = Mathf.Min(0.6f, lit.a * HoofThick * (0.6f + 0.4f * hard) * Mathf.Min(1f, Amount * 2f));
            var p = new ParticleSystem.EmitParams
            {
                position = new Vector3(at.x + Random.Range(-0.15f, 0.15f), floor + 0.25f, at.z + Random.Range(-0.15f, 0.15f)),
                // (carried a short way with the horse, thrown out a little, rising slowly)
                velocity = way * Random.Range(0.04f, 0.16f) + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.15f, 0.5f), Random.Range(-0.4f, 0.4f)),
                startColor = c,
                startSize = HoofSize * Random.Range(0.7f, 1.3f) * (0.6f + 0.6f * hard),
                startLifetime = HoofLife * Random.Range(0.7f, 1.2f),
            };
            _system.Emit(p, 1);
            Emitted++;
        }

        // (a touchdown: the foot or hoof was clear of the ground and is on it now, moving; faster, more and wider)
        private void Step(int key, Vector3 at, float span, bool hoof, Color lit, bool rest)
        {
            float floor = ShowcaseDirector.GroundAt(at);
            float over = at.y - floor, clear = hoof ? 0.16f : 0.13f;
            Vector3 stored = new Vector3(at.x, over, at.z);
            if (_last.TryGetValue(key, out Vector3 before) && span > 0f && over < clear && before.y >= clear)
            {
                float speed = new Vector2(at.x - before.x, at.z - before.z).magnitude / span;
                if (speed > (hoof ? 1.2f : 1.6f))
                {
                    float hard = Mathf.Clamp01(speed / (hoof ? 9f : 5f));
                    int count = hoof ? Mathf.Max(1, Mathf.RoundToInt(HoofPuffs * (0.4f + 0.6f * hard))) : 1;
                    Vector3 way = new Vector3(at.x - before.x, 0f, at.z - before.z) / (span * Mathf.Max(0.01f, speed));
                    Color c = lit;
                    c.a = Mathf.Min(0.6f, lit.a * (hoof ? HoofThick : FootThick) * (0.5f + 0.5f * hard) * Mathf.Min(1f, Amount * 2f));
                    for (int k = 0; k < count; k++)
                    {
                        var p = new ParticleSystem.EmitParams
                        {
                            position = new Vector3(at.x + Random.Range(-0.12f, 0.12f), floor + 0.08f, at.z + Random.Range(-0.12f, 0.12f)),
                            // (thrown back and out a little, carried a short way with the stride, rising slowly)
                            velocity = way * (speed * Random.Range(0.05f, 0.22f)) + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.12f, 0.45f), Random.Range(-0.35f, 0.35f)),
                            startColor = c,
                            startSize = (hoof ? HoofSize : 0.3f) * Random.Range(0.7f, 1.3f) * (0.6f + 0.6f * hard),
                            startLifetime = (hoof ? HoofLife : 1.4f) * Random.Range(0.7f, 1.2f),
                        };
                        _system.Emit(p, 1);
                        Emitted++;
                    }
                    if (Seeds && !rest && _seeds != null)
                    {
                        // grass seeds and chaff kicked up off the stems where the foot struck: small, pale, slow to fall, fluttering in the air
                        var s = new ParticleSystem.EmitParams { position = new Vector3(at.x, floor + 0.12f, at.z) };
                        for (int k = 0; k < 3 * count; k++)
                        {
                            s.velocity = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.5f, 1.4f), Random.Range(-0.5f, 0.5f));
                            s.startSize = Random.Range(0.014f, 0.03f);
                            s.startColor = Shade(Color.Lerp(SeedColour, SeedColour2, Random.value));
                            s.startLifetime = Random.Range(1.2f, 2.6f);
                            _seeds.Emit(s, 1);
                        }
                    }
                }
            }
            _last[key] = stored;
        }

        // ---- grass seeds (slice F1): in the open air, where a foot or hoof strikes the grass
        /// <summary>Seeds and chaff go up with the dust (the open air's grass; the director sets it by the place).</summary>
        public bool Seeds;
        public Color SeedColour = new Color(0.86f, 0.80f, 0.52f, 1f), SeedColour2 = new Color(0.62f, 0.66f, 0.34f, 1f);
        private ParticleSystem _seeds;
        private Material _seedMaterial;
        private float _lastTime = -1;

        private void MakeSeeds()
        {
            var o = new GameObject("Showcase seeds") { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_object.transform.parent, false);
            _seeds = o.AddComponent<ParticleSystem>();
            _seeds.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _seeds.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.maxParticles = 4000;
            main.gravityModifier = 0.12f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var emission = _seeds.emission;
            emission.enabled = false;
            var shape = _seeds.shape;
            shape.enabled = false;
            var drag = _seeds.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.6f;
            var noise = _seeds.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 1.4f;
            var rot = _seeds.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var colour = _seeds.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
            colour.color = fade;
            _seedMaterial = new Material(_material) { hideFlags = HideFlags.DontSave };
            _seedMaterial.SetTexture("_BaseMap", Texture2D.whiteTexture);
            var renderer = o.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _seedMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
