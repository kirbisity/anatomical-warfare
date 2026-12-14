using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// Water thrown up in a ford (lane 5, round 2): the impact's ground strikes (a foot coming down hard, a knee, a fall) that land in a ford throw
    /// drops and leave a spreading ring in place of dust, and a mounted man's horse throws a splash each stride while he moves through it. Particle
    /// Systems emitted by the fight's events and stepped by its time. The fords come from <see cref="Fords"/> (the place's, FX4) or <see cref="Forced"/>.
    /// </summary>
    public sealed class SplashFx
    {
        // (round 24: one generator a call site, seeded again for each event, as new System.Random(seed) was: SeedRandom)
        private readonly SeedRandom _rng0 = new SeedRandom();

        /// <summary>A ford put on every place (the capture's proof), over the place's own.</summary>
        public static Ford? Forced;

        public readonly List<Ford> Fords = new List<Ford>();
        private readonly GameObject _root;
        private readonly ParticleSystem _drops, _rings, _foam;
        private readonly Material _dropMaterial, _ringMaterial, _foamMaterial;
        private readonly List<Ford> _all = new List<Ford>();
        private Vector3[] _rode = new Vector3[0];
        private float[] _owed = new float[0];
        private float _last = float.NaN;
        private int _seed = 1;
        public int Splashes { get; private set; }
        /// <summary>Off: the fords raise dust as dry ground does (the capture's "before").</summary>
        public bool On = true;
        public float Particles = 1f;
        public Color Tint = new Color(0.78f, 0.82f, 0.84f, 1f);

        public SplashFx(Transform parent)
        {
            _root = new GameObject("Water splashes") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            _dropMaterial = ImpactFx.ParticleMaterial(FxParts.Soft(16), false, Color.white, true);
            _ringMaterial = ImpactFx.ParticleMaterial(FxParts.Ring(64), false, Color.white, true);
            _foamMaterial = ImpactFx.ParticleMaterial(FxParts.Soft(32), false, Color.white, true);
            _drops = FxParts.Make(_root.transform, "Drops", _dropMaterial, 3000, 1f, ParticleSystemRenderMode.Stretch);
            var r = _drops.GetComponent<ParticleSystemRenderer>();
            r.velocityScale = 0.04f;
            r.lengthScale = 1.2f;
            FxParts.FadeOut(_drops, 0.7f);
            _rings = FxParts.Make(_root.transform, "Rings", _ringMaterial, 400, 0f, ParticleSystemRenderMode.HorizontalBillboard);
            var grow = _rings.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.15f, 3f, 3f), new Keyframe(1f, 1f, 0.3f, 0.3f)));
            FxParts.FadeOut(_rings, 0.15f);
            _foam = FxParts.Make(_root.transform, "Foam", _foamMaterial, 600, 0f, ParticleSystemRenderMode.HorizontalBillboard);
            FxParts.FadeOut(_foam, 0.2f);
        }

        public IReadOnlyList<Ford> All
        {
            get
            {
                _all.Clear();
                _all.AddRange(Fords);
                if (Forced.HasValue) _all.Add(Forced.Value);
                return _all;
            }
        }

        public float DepthAt(Vector3 p) => On ? SplashRules.DepthAt(All, p) : 0f;

        private struct Pending { public float Seconds; public Vector3 At; public float Strength, Depth; public bool Horse; }
        private readonly List<Pending> _pending = new List<Pending>();

        /// <summary>A ground strike (ImpactFx's, at fight time <paramref name="seconds"/>) at <paramref name="at"/> of <paramref name="strength"/> in water <paramref name="depth"/> deep: thrown at the next <see cref="Update"/>.</summary>
        public void Strike(float seconds, Vector3 at, float strength, float depth, bool horse = false) =>
            _pending.Add(new Pending { Seconds = seconds, At = at, Strength = strength, Depth = depth, Horse = horse });

        private void Throw(Vector3 at, float strength, float depth, bool horse)
        {
            Splashes++;
            SplashSpec s = SplashRules.Of(strength, depth, Particles, horse);
            var rng = _rng0.Reset(_seed++ * 7919);
            float R() => (float)rng.NextDouble();
            // (the water's surface: the ford's own height where it has one over the ground, else just over the ground)
            float surface = Mathf.Max(at.y + 0.02f, SplashRules.SurfaceAt(All, at));
            for (int k = 0; k < s.Drops; k++)
            {
                float turn = R() * 6.2832f, out_ = s.Speed * (0.3f + 0.7f * R());
                float up = s.Up * (0.45f + 0.55f * R());
                _drops.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(at.x + (R() - 0.5f) * 0.15f, surface, at.z + (R() - 0.5f) * 0.15f),
                    velocity = new Vector3(Mathf.Cos(turn) * out_, up, Mathf.Sin(turn) * out_),
                    startLifetime = 2f * up / 9.81f + 0.02f,
                    startSize = s.DropSize * (0.6f + 0.8f * R()),
                    startColor = new Color(Tint.r, Tint.g, Tint.b, 0.85f),
                }, 1);
            }
            _rings.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(at.x, surface, at.z), startSize = s.Ring * 2f, startLifetime = s.RingLife,
                startColor = new Color(Tint.r * 0.8f, Tint.g * 0.82f, Tint.b * 0.85f, 0.22f), rotation = R() * 6.28f,
            }, 1);
            int foam = Mathf.Max(1, s.Drops / 6);
            for (int k = 0; k < foam; k++)
                _foam.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(at.x + (R() - 0.5f) * s.Ring * 0.6f, surface + 0.005f, at.z + (R() - 0.5f) * s.Ring * 0.6f),
                    startSize = s.Ring * (0.3f + 0.4f * R()), startLifetime = s.RingLife * 1.4f, rotation = R() * 6.28f,
                    startColor = new Color(0.86f, 0.88f, 0.88f, 0.18f),
                }, 1);
        }

        /// <summary>Step to <paramref name="seconds"/> (the fight's time); a mounted man moving through a ford splashes each stride.</summary>
        public void Update(float seconds, FrameBuffer drawn, System.Func<Vector3, float> ground)
        {
            float dt = float.IsNaN(_last) ? float.PositiveInfinity : seconds - _last;
            float from = _last;
            _last = seconds;
            if (dt < 0f || dt > 0.5f)
            {
                Clear();
                if (drawn != null) Remember(drawn);
                // (a seek: the strikes the impact replayed for the last moments, thrown at their times)
                from = seconds - 2f;
                dt = 2f;
            }
            if (drawn != null && All.Count > 0)
            {
                if (_rode.Length != drawn.FighterCount) Remember(drawn);
                for (int i = 0; i < drawn.FighterCount; i++)
                {
                    byte flags = drawn.Flags[i];
                    Vector3 p = drawn.Particle(i, P.Pelvis);
                    if (!FrameFlags.Mounted(flags) || FrameFlags.State(flags) == FrameFlags.Out) { _rode[i] = p; continue; }
                    Vector3 step = p - _rode[i];
                    step.y = 0f;
                    _rode[i] = p;
                    Vector3 foot = new Vector3(p.x, ground != null ? ground(p) : 0f, p.z);
                    float depth = DepthAt(foot);
                    if (depth <= 0f) { _owed[i] = 0f; continue; }
                    _owed[i] += step.magnitude;
                    float speed = step.magnitude / Mathf.Max(1e-4f, dt);
                    while (_owed[i] >= SplashRules.HorseStride)
                    {
                        _owed[i] -= SplashRules.HorseStride;
                        Vector3 way = step.sqrMagnitude > 1e-8f ? step.normalized : Vector3.forward;
                        Strike(seconds, foot + way * 0.5f, Mathf.Clamp01(speed / 7f), depth, true);
                    }
                }
            }
            _pending.Sort((x, y) => x.Seconds.CompareTo(y.Seconds));
            float at = from;
            int k = 0;
            for (; k < _pending.Count && _pending[k].Seconds <= seconds; k++)
            {
                Pending p = _pending[k];
                if (p.Seconds < seconds - 2f) continue;
                if (p.Seconds > at) { Step(p.Seconds - at); at = p.Seconds; }
                Throw(p.At, p.Strength, p.Depth, p.Horse);
            }
            _pending.RemoveRange(0, k);
            if (seconds > at) Step(seconds - at);
        }

        private void Step(float dt)
        {
            // (round 4: no array a frame)
            _drops.Simulate(dt, false, false, false); _rings.Simulate(dt, false, false, false); _foam.Simulate(dt, false, false, false);
        }

        private void Remember(FrameBuffer drawn)
        {
            _rode = new Vector3[drawn.FighterCount];
            _owed = new float[drawn.FighterCount];
            for (int i = 0; i < drawn.FighterCount; i++) _rode[i] = drawn.Particle(i, P.Pelvis);
        }

        public int Alive => _drops.particleCount + _rings.particleCount + _foam.particleCount;

        public void Clear()
        {
            foreach (ParticleSystem s in new[] { _drops, _rings, _foam }) { s.Clear(true); FxParts.Prime(s); }
        }

        public void Destroy()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_dropMaterial);
            Object.DestroyImmediate(_ringMaterial);
            Object.DestroyImmediate(_foamMaterial);
        }
    }
}
