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
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(1, 1.7f)));
            var colour = _system.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0, 1) });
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

        /// <summary>A frame has been drawn: puff dust where a foot or hoof that is down has moved, then step the system by the fight's time since the last (a slowed playhead steps it slowly).</summary>
        public void Update(BattleViewer v)
        {
            _object.SetActive(On && !Superseded);
            if (_seeds != null) _seeds.gameObject.SetActive(On && Seeds && !Superseded);
            if (!On || Superseded) return;
            FrameBuffer frame = v.Drawn;
            IFrameSource source = v.Source;
            if (frame == null || source == null) return;
            int advance = frame.Frame - _lastFrame;
            float now = v.Playback.Time;
            float dt = _lastTime < 0 ? 0 : now - _lastTime;
            if (advance < 0 || advance > 4) { _last.Clear(); advance = 0; dt = 0; }
            if (dt < 0 || dt > 0.5f) dt = 0;
            _lastTime = now;
            _lastFrame = frame.Frame;
            for (int i = 0; i < frame.FighterCount; i++)
            {
                if (FrameFlags.State(frame.Flags[i]) == FrameFlags.Out) continue;
                if (FrameFlags.Mounted(frame.Flags[i]))
                {
                    HorseInfo horse = source.Fighter(i).Horse;
                    if (horse == null || frame.Horse == null) continue;
                    int legs = frame.HorseOffset[i] + horse.Capsules * 6;
                    for (int leg = 0; leg < 4; leg++)
                    {
                        int at = legs + (leg * 3 + 2) * 3;   // root, knee, hoof of a leg: nine floats
                        Puff(i * 8 + 2 + leg, new Vector3(frame.Horse[at], frame.Horse[at + 1], frame.Horse[at + 2]), advance, 0.2f, 2, 1.4f);
                    }
                }
                else
                {
                    Puff(i * 8, frame.Particle(i, P.LFoot), advance, 0.1f, 1, 1f);
                    Puff(i * 8 + 1, frame.Particle(i, P.RFoot), advance, 0.1f, 1, 1f);
                }
            }
            if (dt > 0)
            {
                _system.Simulate(dt, true, false, false);
                if (_seeds != null && Seeds) _seeds.Simulate(dt, true, false, false);
            }
        }

        private void Puff(int key, Vector3 at, int advance, float ground, int count, float size)
        {
            if (_last.TryGetValue(key, out Vector3 before) && advance > 0 && at.y < ground && (at - before).sqrMagnitude > 0.0009f && before.y < ground + 0.15f)
            {
                var p = new ParticleSystem.EmitParams { position = new Vector3(at.x, 0.05f, at.z), startColor = Colour, startSize = Random.Range(0.18f, 0.4f) * size };
                for (int k = 0; k < count; k++)
                {
                    p.velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.1f, 0.5f), Random.Range(-0.3f, 0.3f));
                    _system.Emit(p, 1);
                    Emitted++;
                }
                if (Seeds && _seeds != null)
                {
                    // grass seeds and chaff kicked up off the stems where the foot struck: small, pale, slow to fall, fluttering in the air
                    var s = new ParticleSystem.EmitParams { position = new Vector3(at.x, 0.12f, at.z) };
                    for (int k = 0; k < 3 * count; k++)
                    {
                        s.velocity = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.5f, 1.4f), Random.Range(-0.5f, 0.5f));
                        s.startSize = Random.Range(0.014f, 0.03f);
                        s.startColor = Color.Lerp(SeedColour, SeedColour2, Random.value);
                        s.startLifetime = Random.Range(1.2f, 2.6f);
                        _seeds.Emit(s, 1);
                    }
                }
            }
            _last[key] = at;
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
