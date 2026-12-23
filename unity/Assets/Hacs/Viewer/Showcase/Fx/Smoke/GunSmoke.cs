using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// Musket and cannon smoke (lane 5): a shot's flash and its cloud, Unity's ParticleSystem with URP's particle shader (soft particles against the ground and the men).
    /// The cloud is blown a metre or two out of the barrel, slowed hard by the air, swells to two or three metres (a cannon's to seven), rises a little and drifts
    /// downwind for many seconds, so a volley's line stays veiled. Lit cheaply: the puffs take the sun's and the sky's colour when the look is set, not per pixel.
    /// Driven by the shot events the frames carry (<see cref="SmokeRules.Scan"/>); stepped by the fight's own time and, after a seek, the last moments replayed.
    /// </summary>
    public sealed class GunSmoke
    {
        private readonly GameObject _root;
        private readonly ParticleSystem _smoke, _flash;
        private readonly Material _smokeMaterial, _flashMaterial;
        private readonly Texture2D _puff, _star;
        private readonly List<SmokeShot> _shots = new List<SmokeShot>();
        private readonly List<(FightEvent e, GunKind kind)> _found = new List<(FightEvent, GunKind)>();
        private IFrameSource _source;
        private int _scanned;
        private float _last = float.NaN;
        private readonly System.Random _random = new System.Random(1593);
        public bool On = true;
        /// <summary>The wind's drift on the smoke (m/s, Unity axes) and its colour (the sun's and sky's light on grey-white powder smoke, SmokeRules.Light: in the scene's
        /// light units, so it may pass 1; the material's base colour, every puff in the air taking it at once).</summary>
        public Vector3 Drift = new Vector3(0.6f, 0.12f, 0.2f);
        public Color Tint = new Color(0.78f, 0.77f, 0.74f, 1f);
        /// <summary>Shots smoked in all, and clouds in the air now (the proof reads them).</summary>
        public int Fired, CloudsNow;

        public GunSmoke(Transform parent)
        {
            _root = new GameObject("Gun smoke") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            _puff = ImpactFx.Bake(128, (x, y) =>
            {
                // a lumpy cloud: a soft disc broken by two octaves of noise, denser at the middle
                float d = Mathf.Sqrt(x * x + y * y);
                float n = 0.55f * Mathf.PerlinNoise(x * 2.3f + 11.1f, y * 2.3f + 4.7f) + 0.45f * Mathf.PerlinNoise(x * 5.9f + 3.3f, y * 5.9f + 8.2f);
                float edge = Mathf.Clamp01((1f - d) * 1.5f - (1f - n) * 1.3f);
                return edge * edge * (3f - 2f * edge);
            });
            _star = ImpactFx.Bake(64, (x, y) => { float d = Mathf.Sqrt(x * x + y * y); return Mathf.Clamp01(Mathf.Exp(-d * 5f) * 1.4f - 0.05f); });
            _smokeMaterial = ImpactFx.ParticleMaterial(_puff, false, Color.white, false);
            Soft(_smokeMaterial, 0f, 1.2f);
            _flashMaterial = ImpactFx.ParticleMaterial(_star, true, new Color(6f, 4.2f, 2.2f, 1f), false);

            _smoke = Make("Smoke clouds", _smokeMaterial, 4000);
            var main = _smoke.main;
            main.gravityModifier = 0f;
            var drag = _smoke.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 3.2f;
            drag.multiplyDragByParticleSize = false;
            var noise = _smoke.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.2f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var spin = _smoke.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            var colour = _smoke.colorOverLifetime;
            colour.enabled = true;
            colour.color = Ramp((0f, 0.85f), (0.04f, 0.8f), (0.35f, 0.5f), (1f, 0f));
            var grow = _smoke.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.03f, 0.65f), new Keyframe(0.15f, 0.85f), new Keyframe(1f, 1f)));
            _smoke.GetComponent<ParticleSystemRenderer>().sortMode = ParticleSystemSortMode.Distance;

            SetAir(Drift, Tint);
            _flash = Make("Muzzle flash", _flashMaterial, 64);
            var fc = _flash.colorOverLifetime;
            fc.enabled = true;
            fc.color = Ramp((0f, 1f), (1f, 0f));
        }

        /// <summary>The place's air: the wind's drift on the clouds (the velocity module carries it; the drag only slows the burst) and the light's colour on them.</summary>
        public void SetAir(Vector3 drift, Color tint)
        {
            Drift = drift;
            SetLight(tint);
            var v = _smoke.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(drift.x);
            v.y = new ParticleSystem.MinMaxCurve(drift.y);
            v.z = new ParticleSystem.MinMaxCurve(drift.z);
        }

        /// <summary>
        /// The light's colour on the clouds (<see cref="Tint"/>). 12-20: in the material, HDR, not in the puffs' colours: a particle's colour is 8 bits a channel, and a
        /// puff emitted kept its colour while the probe's ambient eased in.
        /// </summary>
        public void SetLight(Color tint)
        {
            Tint = tint;
            _smokeMaterial.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, 1f));
        }

        internal static void Soft(Material m, float near, float far)
        {
            m.SetFloat("_SoftParticlesEnabled", 1f);
            m.SetFloat("_SoftParticlesNearFadeDistance", near);
            m.SetFloat("_SoftParticlesFarFadeDistance", far);
            m.SetVector("_SoftParticleFadeParams", new Vector4(near, 1f / Mathf.Max(0.01f, far - near), 0, 0));
            m.EnableKeyword("_SOFTPARTICLES_ON");
        }

        private static Gradient Ramp(params (float t, float a)[] keys)
        {
            var g = new Gradient();
            var c = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) };
            var a = new GradientAlphaKey[keys.Length];
            for (int i = 0; i < keys.Length; i++) a[i] = new GradientAlphaKey(keys[i].a, keys[i].t);
            g.SetKeys(c, a);
            return g;
        }

        private ParticleSystem Make(string name, Material material, int most)
        {
            var o = new GameObject(name) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_root.transform, false);
            var s = o.AddComponent<ParticleSystem>();
            s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = s.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.startSpeed = 0f;
            var emission = s.emission;
            emission.enabled = false;
            var shape = s.shape;
            shape.enabled = false;
            var r = o.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Prime(s);
            return s;
        }

        /// <summary>A system never played takes no Emit (a probe found 0 particles after Emit on a stopped system, 10 after a restart): start it paused.</summary>
        private static void Prime(ParticleSystem s) => s.Simulate(0.0001f, false, true, false);

        /// <summary>A new fight: forget its shots.</summary>
        public void Open(IFrameSource source)
        {
            _source = source;
            _scanned = 0;
            _shots.Clear();
            Clear();
        }

        public void Clear()
        {
            _smoke.Clear(true);
            _flash.Clear(true);
            Prime(_smoke); Prime(_flash);
            _last = float.NaN;
        }

        /// <summary>The playhead at <paramref name="seconds"/>, the drawn frame <paramref name="drawn"/>: take in the new shots, fire them, step the clouds.</summary>
        public void Update(IFrameSource source, float seconds, FrameBuffer drawn)
        {
            _root.SetActive(On);
            if (!On || source == null) return;
            if (!ReferenceEquals(source, _source)) Open(source);
            // (round 2: the shots the record logs (v14, U-SHOTS: IFrameSource.ShotsAt): each gun round, misses too, from its muzzle; its way toward where
            // the same man's shot came down (LandingsAt) where that is logged, else along his barrel in the drawn frame; a bow's shot raises no smoke)
            int now = Mathf.FloorToInt(seconds / Mathf.Max(1e-6f, source.FrameSeconds) + 1e-4f);
            System.Func<int, string> weaponOf = null;
            for (int f = Mathf.Max(_scanned, 0); f <= now && f < source.FrameCount; f++)
            {
                _fired.Clear();
                source.ShotsAt(f, _fired);
                foreach (FightShot shot in _fired)
                {
                    GunKind kind = SmokeRules.KindOf(shot.Text);
                    if (kind == GunKind.None && !SmokeRules.IsQuiet(shot.Text)) { weaponOf ??= WeaponOf(source, drawn); kind = SmokeRules.KindOf(weaponOf(shot.Shooter)); }
                    if (kind == GunKind.None) continue;
                    Vector3 way = Vector3.zero;
                    Vector3 barrel = MuzzleOf(drawn, shot.Shooter, ref way);
                    Vector3 muzzle = shot.Point != Vector3.zero ? shot.Point : barrel;
                    if (LandingOf(source, shot, out Vector3 landed)) way = landed - muzzle;
                    _shots.Add(new SmokeShot { Seconds = shot.Frame * source.FrameSeconds, Muzzle = muzzle, Way = way, Kind = kind, Shooter = shot.Shooter });
                }
            }
            _scanned = Mathf.Max(_scanned, now + 1);
            Advance(seconds);
        }

        private readonly List<FightShot> _fired = new List<FightShot>(), _landings = new List<FightShot>();

        /// <summary>Where <paramref name="shot"/> came down: its shooter's next landing within two seconds (a missed arrow's and a ball that only hits ground are not logged).</summary>
        private bool LandingOf(IFrameSource source, FightShot shot, out Vector3 at)
        {
            int last = Mathf.Min(source.FrameCount - 1, shot.Frame + Mathf.CeilToInt(2f / Mathf.Max(1e-6f, source.FrameSeconds)));
            for (int f = shot.Frame; f <= last; f++)
            {
                _landings.Clear();
                source.LandingsAt(f, _landings);
                foreach (FightShot l in _landings) if (l.Shooter == shot.Shooter) { at = l.Point; return true; }
            }
            at = Vector3.zero;
            return false;
        }

        /// <summary>A shot from outside the frames (a capture's demonstration, or a future event the hub adds): smoke it at the fight's <paramref name="seconds"/>.</summary>
        public void Add(SmokeShot shot) => _shots.Add(shot);

        /// <summary>Step to <paramref name="seconds"/>: the shots passed fired in order, the systems stepped by the fight's time between them; after a seek the clouds still hanging replayed.</summary>
        public void Advance(float seconds)
        {
            float linger = ShowcaseQuality.Spec.SmokeLinger * 1.6f;
            float dt = float.IsNaN(_last) ? float.PositiveInfinity : seconds - _last;
            if (dt < 0f || dt > 0.5f)
            {
                _smoke.Clear(true); _flash.Clear(true);
                Prime(_smoke); Prime(_flash);
                _last = seconds - linger;
                dt = linger;
            }
            if (dt <= 0f) return;
            float from = _last;
            float at = from;
            for (int i = 0; i < _shots.Count; i++)
            {
                SmokeShot s = _shots[i];
                if (s.Seconds <= from || s.Seconds > seconds) continue;
                Step(s.Seconds - at);
                at = s.Seconds;
                Fire(s);
            }
            Step(seconds - at);
            _last = seconds;
            CloudsNow = _smoke.particleCount;
        }

        private void Step(float dt)
        {
            if (dt <= 0f) return;
            if (_smoke.particleCount > 0) _smoke.Simulate(dt, false, false, false);
            if (_flash.particleCount > 0) _flash.Simulate(dt, false, false, false);
        }

        private void Fire(SmokeShot s)
        {
            QualitySpec q = ShowcaseQuality.Spec;
            var (puffs, speed, start, end, life) = SmokeRules.Cloud(s.Kind, q.SmokeLinger);
            int n = Mathf.Max(3, Mathf.RoundToInt(puffs * Mathf.Max(0.35f, q.Particles)));
            // (the budget: past the step's clouds in the air, the oldest thin out on their own; a new one takes fewer puffs)
            if (_smoke.particleCount > q.SmokeMost * 14) n = Mathf.Max(2, n / 3);
            Vector3 way = s.Way.sqrMagnitude > 1e-4f ? s.Way.normalized : Vector3.forward;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                float share = (float)_random.NextDouble();
                // (a shot's cloud is out to most of its size within the first second; then it swells slowly as it thins)
                // (most of the cloud goes out along the barrel, slowed by the air; a ring of it rolls out sideways at the muzzle)
                Vector3 jitter = new Vector3((float)_random.NextDouble() - 0.5f, (float)_random.NextDouble() - 0.5f, (float)_random.NextDouble() - 0.5f);
                Vector3 v = way * speed * (0.25f + share) + jitter * speed * 0.7f;
                p.position = s.Muzzle + way * 0.05f;
                p.velocity = v;
                float big = Mathf.Lerp(start, end, 0.35f + 0.65f * (float)_random.NextDouble());
                p.startSize = big;
                p.startLifetime = life * (0.6f + 0.4f * (float)_random.NextDouble());
                p.rotation = (float)_random.NextDouble() * 360f;
                float shade = 0.82f + 0.18f * (float)_random.NextDouble();
                p.startColor = new Color(shade, shade, shade, s.Kind == GunKind.Cannon ? 0.6f : 0.42f);
                _smoke.Emit(p, 1);
            }
            var flash = new ParticleSystem.EmitParams
            {
                position = s.Muzzle + way * (s.Kind == GunKind.Cannon ? 0.6f : 0.15f),
                startSize = s.Kind == GunKind.Cannon ? 2.2f : 0.55f,
                startLifetime = s.Kind == GunKind.Cannon ? 0.12f : 0.06f,
                startColor = Color.white,
                velocity = Vector3.zero,
            };
            _flash.Emit(flash, 1);
            Fired++;
        }

        /// <summary>The muzzle of <paramref name="fighter"/>'s main weapon in <paramref name="drawn"/> (its tip), and the barrel's way; zero when he holds none.</summary>
        public static Vector3 MuzzleOf(FrameBuffer drawn, int fighter, ref Vector3 way)
        {
            if (drawn == null || fighter < 0 || fighter >= drawn.FighterCount || !FrameFlags.HasMain(drawn.Flags[fighter])) return Vector3.zero;
            int k = fighter * 6;
            var tail = new Vector3(drawn.Main[k], drawn.Main[k + 1], drawn.Main[k + 2]);
            var tip = new Vector3(drawn.Main[k + 3], drawn.Main[k + 4], drawn.Main[k + 5]);
            way = tip - tail;
            return tip;
        }

        private static System.Func<int, string> WeaponOf(IFrameSource source, FrameBuffer drawn) => fighter =>
        {
            if (drawn == null || fighter < 0 || fighter >= drawn.FighterCount || !FrameFlags.HasMain(drawn.Flags[fighter])) return null;
            int kind = drawn.MainKind[fighter];
            return kind < source.Weapons.Count ? source.Weapons[kind].Kind : null;
        };

        public void Destroy()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            foreach (Object o in new Object[] { _smokeMaterial, _flashMaterial, _puff, _star }) if (o != null) Object.DestroyImmediate(o);
        }
    }
}
