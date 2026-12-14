using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// The landed blow's puff (lane 5, round 2, <see cref="HitRules"/>): dust and fibre out of a struck man's clothes, the spray off soaked cloth, snow off
    /// a snowy man, thrown out of him along the blow's normal at the event's point. Read from the record's events as the playhead passes them; a seek
    /// replays the last second. FX-B's blood is untouched (its drops, stains and marks are the page's).
    /// </summary>
    public sealed class HitFx
    {
        // (round 24: one generator a call site, seeded again for each event, as new System.Random(seed) was: SeedRandom)
        private readonly SeedRandom _rng0 = new SeedRandom();
        private readonly SeedRandom _rng1 = new SeedRandom();
        private readonly SeedRandom _rng2 = new SeedRandom();

        private const float Window = 1.2f;
        private readonly GameObject _root;
        private readonly ParticleSystem _dust, _spray;
        private readonly Material _dustMaterial, _sprayMaterial;
        private IFrameSource _source;
        private int _next;
        private float _last = float.NaN;
        public float Wet, Snow, Particles = 1f;
        public Color DustTone = new Color(0.62f, 0.57f, 0.5f, 1f);
        public int Puffs { get; private set; }
        public bool On = true;

        public HitFx(Transform parent)
        {
            _root = new GameObject("Hit puffs") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            _dustMaterial = ImpactFx.ParticleMaterial(FxParts.Soft(32), false, Color.white, true);
            _sprayMaterial = ImpactFx.ParticleMaterial(FxParts.Soft(16), false, Color.white, true);
            _dust = FxParts.Make(_root.transform, "Cloth dust", _dustMaterial, 800, -0.02f);
            var drag = _dust.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 4f;
            var grow = _dust.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.6f));
            FxParts.FadeOut(_dust, 0.1f);
            _spray = FxParts.Make(_root.transform, "Cloth spray", _sprayMaterial, 1200, 1f, ParticleSystemRenderMode.Stretch);
            var r = _spray.GetComponent<ParticleSystemRenderer>();
            r.velocityScale = 0.03f;
            FxParts.FadeOut(_spray, 0.6f);
        }

        public void Open(IFrameSource source)
        {
            _source = source;
            _next = 0;
            _last = float.NaN;
            Clear();
        }

        public void Update(IFrameSource source, float seconds)
        {
            if (source != _source) Open(source);
            _root.SetActive(On);
            if (_source == null || !On) return;
            float dt = float.IsNaN(_last) ? float.PositiveInfinity : seconds - _last;
            float frame = _source.FrameSeconds;
            if (dt < 0f || dt > 0.5f)
            {
                Clear();
                float from = seconds - Window;
                _next = 0;
                var events = _source.Events;
                while (_next < events.Count && events[_next].Frame * frame < from) _next++;
                // replay the window's blows in order, each stepped to now
                float at = from;
                while (_next < events.Count && events[_next].Frame * frame <= seconds)
                {
                    float t = events[_next].Frame * frame;
                    if (t > at) { Step(t - at); at = t; }
                    Throw(events[_next], _next);
                    _next++;
                }
                if (seconds > at) Step(seconds - at);
            }
            else if (dt > 0f)
            {
                var events = _source.Events;
                float at = _last;
                while (_next < events.Count && events[_next].Frame * frame <= seconds)
                {
                    float t = Mathf.Max(at, events[_next].Frame * frame);
                    if (t > at) { Step(t - at); at = t; }
                    Throw(events[_next], _next);
                    _next++;
                }
                if (seconds > at) Step(seconds - at);
            }
            _last = seconds;
        }

        private void Step(float dt)
        {
            _dust.Simulate(dt, false, false, false);
            _spray.Simulate(dt, false, false, false);
        }

        private void Throw(FightEvent e, int index)
        {
            if (e.Kind == FightShots.LandKind) { Land(e, index); return; }
            HitSpec s = HitRules.Of(e, Wet, Snow, Particles);
            // (a recorded fight's landed blow throws the sweat a live one's does (LiveExtras.Blow, render.js showImpact's pale spray): impulse / 2 drops, at most 14)
            if (e.Kind == "landed" && !(_source is LiveJsFrames)) Sweat(e, index);
            if (s.Dust + s.Spray + s.Snow == 0) return;
            Puffs++;
            var rng = _rng0.Reset(index * 6151 + 3);
            float R() => (float)rng.NextDouble();
            Vector3 n = e.Has(FightEvent.NormalGiven) && e.Normal.sqrMagnitude > 1e-6f ? e.Normal.normalized : Vector3.up;
            for (int k = 0; k < s.Dust; k++)
            {
                Vector3 v = (n * (0.6f + 1.4f * s.Strength) + Random3(rng) * 0.7f) * (0.5f + 0.5f * R());
                float shade = 0.85f + 0.3f * R();
                _dust.Emit(new ParticleSystem.EmitParams
                {
                    position = e.Point + n * 0.04f, velocity = v, startSize = s.Size * (0.6f + 0.8f * R()), startLifetime = 0.5f + 0.5f * R(), rotation = R() * 6.28f,
                    startColor = new Color(DustTone.r * shade, DustTone.g * shade, DustTone.b * shade, 0.16f + 0.12f * s.Strength),
                }, 1);
            }
            for (int k = 0; k < s.Snow; k++)
                _dust.Emit(new ParticleSystem.EmitParams
                {
                    position = e.Point + n * 0.04f, velocity = (n * (0.5f + s.Strength) + Random3(rng) * 0.6f) * (0.5f + 0.5f * R()),
                    startSize = s.Size * (0.5f + 0.6f * R()), startLifetime = 0.6f + 0.5f * R(), rotation = R() * 6.28f,
                    startColor = new Color(0.93f, 0.95f, 0.98f, 0.35f),
                }, 1);
            for (int k = 0; k < s.Spray; k++)
            {
                Vector3 v = n * (1.2f + 2.6f * s.Strength) * (0.4f + 0.6f * R()) + Random3(rng) * 1.1f + Vector3.up * 0.8f * R();
                _spray.Emit(new ParticleSystem.EmitParams
                {
                    position = e.Point + n * 0.03f, velocity = v, startSize = 0.006f + 0.008f * R(), startLifetime = 0.35f + 0.35f * R(),
                    startColor = new Color(0.8f, 0.83f, 0.86f, 0.6f),
                }, 1);
            }
        }

        /// <summary>
        /// A shot coming down (the "shotLand" events IFrameSource.LandingsAt reads, v14): a miss or a wall kicks up the ground (dust and earth, or a splash in
        /// a ford); a man or a horse struck takes the impact's puff off his clothes (his blood is FX-B's).
        /// </summary>
        private void Land(FightEvent e, int index)
        {
            Landed++;
            var rng = _rng1.Reset(index * 7727 + 11);
            float R() => (float)rng.NextDouble();
            bool ground = HitRules.KicksGround(e.Text);
            float share = Mathf.Clamp(Particles, 0.3f, 1f);
            if (ground)
            {
                float depth = ImpactFx.Water != null ? ImpactFx.Water.DepthAt(e.Point) : 0f;
                if (depth > 0f) { ImpactFx.Water.Strike(e.Frame * _source.FrameSeconds, e.Point, 0.7f, depth); return; }
                int puffs = Mathf.RoundToInt(10 * share), clods = Mathf.RoundToInt(14 * share);
                for (int k = 0; k < puffs; k++)
                {
                    float turn = R() * 6.2832f, out_ = 0.4f + 0.9f * R();
                    float shade = 0.85f + 0.3f * R();
                    _dust.Emit(new ParticleSystem.EmitParams
                    {
                        position = e.Point + new Vector3(0, 0.05f, 0), velocity = new Vector3(Mathf.Cos(turn) * out_, 0.8f + 1.8f * R(), Mathf.Sin(turn) * out_),
                        startSize = 0.18f + 0.25f * R(), startLifetime = 0.9f + 0.8f * R(), rotation = R() * 6.28f,
                        startColor = new Color(DustTone.r * shade, DustTone.g * shade, DustTone.b * shade, 0.35f),
                    }, 1);
                }
                for (int k = 0; k < clods; k++)
                {
                    float turn = R() * 6.2832f, out_ = 0.5f + 1.6f * R();
                    _spray.Emit(new ParticleSystem.EmitParams
                    {
                        position = e.Point + new Vector3(0, 0.03f, 0), velocity = new Vector3(Mathf.Cos(turn) * out_, 1.6f + 2.6f * R(), Mathf.Sin(turn) * out_),
                        startSize = 0.012f + 0.02f * R(), startLifetime = 0.5f + 0.3f * R(),
                        startColor = new Color(DustTone.r * 0.45f, DustTone.g * 0.4f, DustTone.b * 0.35f, 1f),
                    }, 1);
                }
                return;
            }
            // a man or a horse struck: the ball's puff off him (a bullet's blow is hard and blunt)
            Throw(new FightEvent { Kind = "landed", Point = e.Point, Impulse = 30f, Edge = 0f, Frame = e.Frame }, index);
        }

        private void Sweat(FightEvent e, int index)
        {
            int count = Mathf.Min(14, Mathf.FloorToInt(e.Impulse / 2f + 0.5f));
            if (count <= 0) return;
            var rng = _rng2.Reset(index * 3301 + 5);
            float R() => (float)rng.NextDouble();
            Vector3 n = e.Has(FightEvent.NormalGiven) && e.Normal.sqrMagnitude > 1e-6f ? e.Normal.normalized : Vector3.up;
            for (int k = 0; k < count; k++)
            {
                Vector3 way = (n + new Vector3(R() - 0.5f, R() * 0.8f, R() - 0.5f)).normalized;
                _spray.Emit(new ParticleSystem.EmitParams
                {
                    position = e.Point, velocity = way * (1.5f + R() * 1.4f), startSize = 0.012f + 0.01f * R(), startLifetime = 0.6f,
                    startColor = new Color(0.86f, 0.86f, 0.82f, 0.75f),
                }, 1);
            }
            Sweated += count;
        }

        /// <summary>Sweat drops thrown by recorded blows so far.</summary>
        public int Sweated { get; private set; }

        /// <summary>The shots come down so far (the capture's log).</summary>
        public int Landed { get; private set; }

        private static Vector3 Random3(SeedRandom r) => new Vector3(r.F() - 0.5f, r.F() - 0.5f, r.F() - 0.5f) * 2f;

        public int Alive => _dust.particleCount + _spray.particleCount;

        public void Clear()
        {
            _dust.Clear(true); FxParts.Prime(_dust);
            _spray.Clear(true); FxParts.Prime(_spray);
        }

        public void Destroy()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_dustMaterial);
            Object.DestroyImmediate(_sprayMaterial);
        }
    }
}
