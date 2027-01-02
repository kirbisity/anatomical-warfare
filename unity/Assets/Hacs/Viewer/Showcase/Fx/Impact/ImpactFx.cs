using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// The clash and the ground (slice FX-A): what <see cref="ImpactPlan"/> says a fight throws off, drawn Unity's way (ParticleSystem with URP's particle shaders, HDR sparks for the
    /// bloom, pooled lights that light the men, a ribbon for the blade's streak). Replaces the showcase's first sparks and dust (<see cref="ShowcaseSparks"/> and
    /// <see cref="ShowcaseDust"/> stand down once this is attached). When and where and how much is the plan's (the page's rules, PARITY D30); how it looks is free.
    ///
    /// Integration (one call each): <c>_impact = ImpactFx.Attach(director, cut)</c> when the cut is set; after PlaceCut each frame <c>_impact.Update(v.Playback.Time, v.Drawn)</c> and
    /// <c>_impact.ApplyFeel(camera, c)</c> (c the CutCamera PlaceCut placed). Stepped by the fight's own time and stateless to a seek: after a jump (a new shot, a scrub) it
    /// replays the last moments from the plan, so a still at a record's contact shows what that contact threw.
    /// </summary>
    public sealed class ImpactFx
    {
        // (round 24: one generator a call site, seeded again for each event, as new System.Random(seed) was: SeedRandom)
        private readonly SeedRandom _rng0 = new SeedRandom();
        private readonly SeedRandom _rng1 = new SeedRandom();
        private readonly SeedRandom _rng2 = new SeedRandom();

        // ---- free looks (not the page's numbers)
        private const float SparkWidth = 1.5f, SparkHot = 5f, FlashHot = 3.2f, FlashScale = 2.4f, LightGain = 3f, DustBoost = 1.7f, TrailBoost = 0.12f;
        private const float Window = 4.5f;

        private readonly ShowcaseDirector _director;
        private readonly ShowcaseCut _cut;
        private readonly IFrameSource _source;
        public readonly ImpactPlan Plan;
        private readonly GameObject _root;
        private readonly ParticleSystem _clash, _deflect, _flash, _chips, _dust, _clods, _spray, _bits;
        private readonly Material _hot, _flashMaterial, _soft, _solid;
        private readonly Texture2D _dotTexture, _starTexture, _puffTexture, _clodTexture;
        private readonly Light[] _lights = new Light[2];
        private readonly BladeTrail _trail;
        private float _last = float.NaN, _now;
        private int _burstAt, _groundAt;
        public bool On = true;
        /// <summary>C1: the ground's dust as a place's look wants it (the Colosseum's dry sand): its thickness, its puffs' size and their life, over the rule's own (1: the rule's).</summary>
        public static float DustGain = 1f, DustWide = 1f, DustLong = 1f;

        /// <summary>What was struck (sparks bursts, chips, ground events), for the capture's log.</summary>
        public int Struck, Chipped, Grounded, Replays;

        /// <summary>The effects of the director's fight and cut; stands the showcase's first sparks and dust down.</summary>
        public static ImpactFx Attach(ShowcaseDirector director, ShowcaseCut cut)
        {
            IFrameSource source = director.Viewer.Source;
            float wet = Shader.GetGlobalVector(Hacs.Viewer.Env.EnvGlobals.Wet).x;
            string place = ShowcaseLooks.PlaceOf(source);
            bool open = ShowcaseDirector.OpenAir;
            var options = new ImpactPlan.Options
            {
                A = cut != null ? cut.A : 0,
                B = cut != null ? cut.B : 1,
                Loose = ShowcaseDirector.KickedAmount(place) * ImpactRules.DryShare(open ? wet : 0f, false),
                Wet = open ? wet : 0f,
                Ground = ShowcaseDirector.GroundAt,
                Tracks = place != null && Places.PlaceDress.For(place).Tracks > 0f,
            };
            ShowcaseSparks.Superseded = true;
            ShowcaseDust.Superseded = true;
            // (round 4: the plan's events at once, its ground dust grown over the first frames (GrowFrames a frame): a replay opened at once, not after the
            // whole record was read (117 ms on sarhu60's 60 men))
            var plan = ImpactPlan.Begin(source, options);
            plan.Extend(source, options, Whole ? int.MaxValue : GrowFrames);
            return new ImpactFx(director, cut, source, plan) { _growOptions = options };
        }

        /// <summary>Set by who knows the floors of the place played (a story: Player/Story/StoryGround): whether the ground at a point keeps the mark of a foot; null: everywhere the place has marks.</summary>
        public static System.Func<Vector3, bool> KeepsMarks;

        /// <summary>
        /// The effects of a live fight (slice LS3): the plan starts empty and takes in each frame's events as they come (<see cref="ImpactPlan.Extend"/>), the clash's sparks and
        /// the ground's dust struck as the picture reaches them, the camera's jolt and narrowing (<see cref="ApplyLiveFeel"/>) aged in real seconds. Both men are "the player" (a watch).
        /// </summary>
        public static ImpactFx AttachLive(ShowcaseDirector director, int a = 0, int b = 1)
        {
            IFrameSource source = director.Viewer.Source;
            float wet = Shader.GetGlobalVector(Hacs.Viewer.Env.EnvGlobals.Wet).x;
            string place = ShowcaseLooks.PlaceOf(source);
            bool open = ShowcaseDirector.OpenAir;
            var options = new ImpactPlan.Options
            {
                A = a, B = b,
                Loose = ShowcaseDirector.KickedAmount(place) * ImpactRules.DryShare(open ? wet : 0f, false),
                Wet = open ? wet : 0f,
                Ground = ShowcaseDirector.GroundAt,
                Tracks = place != null && Places.PlaceDress.For(place).Tracks > 0f,
                Keeps = at => KeepsMarks == null || KeepsMarks(at),
            };
            ShowcaseSparks.Superseded = true;
            ShowcaseDust.Superseded = true;
            var fx = new ImpactFx(director, null, source, ImpactPlan.Begin(source, options)) { _liveOptions = options };
            // (final: the men this plan reads; the director's dust reads the hooves and the other men's feet)
            if (director.Dust != null) director.Dust.ReadElsewhere = fx.Plan.Reads;
            return fx;
        }

        private ImpactPlan.Options _liveOptions, _growOptions;
        /// <summary>How many of a record's frames a replay's plan takes in a frame until it holds them all (about 1.3 ms a frame on sarhu60's 60 men: 1200 frames in 150).</summary>
        public const int GrowFrames = 8;
        /// <summary>The plan built whole when attached, as before round 4 (the captures: a still is shot from a frame the growing plan may not have reached).</summary>
        public static bool Whole;
        /// <summary>The plan holds the whole record (a replay's, grown; a live fight's always as far as it has come).</summary>
        public bool PlanWhole => _growOptions == null || Plan.GroundFrames >= _source.FrameCount;

        /// <summary>Take in the rest of the record at once (a still is shot from a frame the plan may not have reached).</summary>
        public void PlanAll()
        {
            if (_growOptions == null || PlanWhole) return;
            Plan.Extend(_source, _growOptions);
        }
        public bool IsLive => _liveOptions != null;
        /// <summary>Whether this plays <paramref name="source"/>'s record (not a live fight's).</summary>
        public bool Plays(IFrameSource source) => ReferenceEquals(_source, source) && _liveOptions == null;

        public ImpactFx(ShowcaseDirector director, ShowcaseCut cut, IFrameSource source, ImpactPlan plan)
        {
            _director = director;
            _cut = cut;
            _source = source;
            Plan = plan;
            _root = new GameObject("Impact fx") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(director.transform, false);

            _dotTexture = Bake(32, (x, y) => { float d = Mathf.Sqrt(x * x + y * y); float a = Mathf.Clamp01(1f - d); return a * a * a; });
            _starTexture = Bake(64, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                float core = Mathf.Exp(-d * 9f);
                float spike = Mathf.Exp(-Mathf.Abs(x) * 55f) * Mathf.Exp(-Mathf.Abs(y) * 2.6f) + Mathf.Exp(-Mathf.Abs(y) * 55f) * Mathf.Exp(-Mathf.Abs(x) * 2.6f);
                float diagonal = 0.35f * (Mathf.Exp(-Mathf.Abs(x - y) * 40f) + Mathf.Exp(-Mathf.Abs(x + y) * 40f)) * Mathf.Exp(-d * 4.5f);
                return Mathf.Clamp01(core * 1.3f + spike * 0.8f + diagonal) * Mathf.Clamp01(1.2f - d);
            });
            _puffTexture = Bake(64, Puff);
            _clodTexture = Bake(16, (x, y) => { float d = Mathf.Sqrt(x * x + y * y); return d < 0.8f + 0.12f * Mathf.PerlinNoise(x * 5f + 3f, y * 5f) ? 1f : 0f; });

            _hot = ParticleMaterial(_dotTexture, true, new Color(SparkHot, SparkHot * 0.8f, SparkHot * 0.55f, 1f), false);
            _flashMaterial = ParticleMaterial(_starTexture, true, new Color(FlashHot, FlashHot, FlashHot, 1f), false);
            _soft = ParticleMaterial(_puffTexture, false, Color.white, false);
            GunSmoke.Soft(_soft, 0f, 0.6f);
            _solid = ParticleMaterial(_clodTexture, false, Color.white, false);

            _clash = Make("Sparks clash", _hot, ParticleSystemRenderMode.Stretch, 1500, ImpactRules.Clash.Gravity);
            _deflect = Make("Sparks deflect", _hot, ParticleSystemRenderMode.Stretch, 3000, ImpactRules.Deflect.Gravity);
            foreach (ParticleSystem s in new[] { _clash, _deflect }) Spark(s);
            _flash = Make("Spark flash", _flashMaterial, ParticleSystemRenderMode.Billboard, 40, 0f);
            Flash(_flash);
            _chips = Make("Chips", _solid, ParticleSystemRenderMode.Billboard, 600, 1f);
            Fade(_chips, 0.7f);
            _dust = Make("Ground dust", _soft, ParticleSystemRenderMode.Billboard, 4000, 0.004f);
            Dust(_dust);
            _clods = Make("Mud clods", _solid, ParticleSystemRenderMode.Stretch, 2500, 1f);
            Drawn(_clods, 0.012f);
            Fade(_clods, 0.85f);
            _spray = Make("Wet spray", _soft, ParticleSystemRenderMode.Stretch, 2500, 1f);
            Spray(_spray);
            _bits = Make("Grass bits", _solid, ParticleSystemRenderMode.Stretch, 3000, 0.15f);
            Drawn(_bits, 0.01f);
            Bits(_bits);

            for (int i = 0; i < _lights.Length; i++)
            {
                var o = new GameObject("Impact light " + i) { hideFlags = HideFlags.DontSave };
                o.transform.SetParent(_root.transform, false);
                var l = o.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.enabled = false;
                _lights[i] = l;
            }
            _trail = new BladeTrail(_root.transform, source, plan, cut != null ? cut.A : 0, cut != null ? cut.B : 1, TrailBoost);
        }

        // ---- the systems

        private ParticleSystem Make(string name, Material material, ParticleSystemRenderMode mode, int most, float gravity)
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
            main.maxParticles = most;
            main.gravityModifier = gravity;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var renderer = o.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = mode;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // (lane 5: a system never played takes no Emit in the editor, so a capture drew none of these: start it paused)
            system.Simulate(0.0001f, false, true, false);
            return system;
        }

        /// <summary>Drawn out along its flight, the more the faster: facing the lens as they flew, a clod of mud and a seed were flat black and yellow discs.</summary>
        private static void Drawn(ParticleSystem s, float byWay)
        {
            var r = s.GetComponent<ParticleSystemRenderer>();
            r.lengthScale = 1.4f;
            r.velocityScale = byWay;
        }

        private static void Over(ParticleSystem s, Gradient colour, AnimationCurve size)
        {
            var c = s.colorOverLifetime;
            c.enabled = colour != null;
            if (colour != null) c.color = colour;
            var z = s.sizeOverLifetime;
            z.enabled = size != null;
            if (size != null) z.size = new ParticleSystem.MinMaxCurve(1f, size);
        }

        private static Gradient Ramp(params (Color c, float t, float a)[] keys)
        {
            var g = new Gradient();
            var colours = new GradientColorKey[keys.Length];
            var alphas = new GradientAlphaKey[keys.Length];
            for (int i = 0; i < keys.Length; i++) { colours[i] = new GradientColorKey(keys[i].c, keys[i].t); alphas[i] = new GradientAlphaKey(keys[i].a, keys[i].t); }
            g.SetKeys(colours, alphas);
            return g;
        }

        /// <summary>A spark cools from white-yellow through orange to a dull red as it falls and thins to nothing (free look; the page's: tint 0..1 white-yellow to orange).</summary>
        private static void Spark(ParticleSystem s)
        {
            Over(s, Ramp((Color.white, 0f, 1f), (new Color(1f, 0.62f, 0.3f), 0.4f, 1f), (new Color(0.75f, 0.2f, 0.08f), 0.8f, 0.7f), (new Color(0.4f, 0.08f, 0.03f), 1f, 0f)),
                new AnimationCurve(new Keyframe(0, 1f), new Keyframe(0.7f, 0.7f), new Keyframe(1, 0.15f)));
            var r = s.GetComponent<ParticleSystemRenderer>();
            r.velocityScale = 0.022f;
            r.lengthScale = 1.4f;
        }

        private static void Flash(ParticleSystem s) => Over(s, Ramp((Color.white, 0f, 1f), (Color.white, 1f, 0f)), new AnimationCurve(new Keyframe(0, 0.55f), new Keyframe(1, 1.25f)));

        private static void Fade(ParticleSystem s, float from) => Over(s, Ramp((Color.white, 0f, 1f), (Color.white, from, 1f), (Color.white, 1f, 0f)), null);

        private static void Dust(ParticleSystem s)
        {
            // the puff swells fast then slowly (the page: grow 0.35-0.65 of its life), eased in and out, slowed by the air
            Over(s, Ramp((Color.white, 0f, 0f), (Color.white, 0.1f, 1f), (Color.white, 1f, 0f)), new AnimationCurve(new Keyframe(0, 0.12f), new Keyframe(0.3f, 0.75f), new Keyframe(1, 1f)));
            var drag = s.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 2.2f;
            var noise = s.noise;
            noise.enabled = true;
            noise.strength = 0.18f;
            noise.frequency = 0.7f;
            var rot = s.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
        }

        private static void Spray(ParticleSystem s)
        {
            Over(s, Ramp((Color.white, 0f, 0.9f), (Color.white, 0.6f, 0.6f), (Color.white, 1f, 0f)), new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.3f)));
            var r = s.GetComponent<ParticleSystemRenderer>();
            r.velocityScale = 0.018f;
            r.lengthScale = 1.6f;
        }

        private static void Bits(ParticleSystem s)
        {
            Over(s, Ramp((Color.white, 0f, 1f), (Color.white, 0.75f, 1f), (Color.white, 1f, 0f)), null);
            var drag = s.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.8f;
            var noise = s.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 1.3f;
        }

        /// <summary>
        /// A puff of dust's thickness over its square (-1 to 1 each way): dense in the middle and thinning all the way out, its rim torn by two sizes of noise and nothing at the square's
        /// edge. (It was a round smooth step: a dozen on one spot filled up to flat discs with a rim.)
        /// </summary>
        internal static float Puff(float x, float y)
        {
            float broad = Mathf.PerlinNoise(x * 2.3f + 7.3f, y * 2.3f + 2.9f), fine = Mathf.PerlinNoise(x * 6.1f + 3.7f, y * 6.1f + 9.2f);
            float d = Mathf.Sqrt(x * x + y * y), torn = d * (1.35f - 0.5f * broad - 0.2f * fine);
            return Mathf.Exp(-3.2f * torn * torn) * Mathf.Clamp01(2.2f * (1f - d)) * (0.7f + 0.3f * fine);
        }

        internal static Texture2D Bake(int size, System.Func<float, float, float> alpha)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(alpha(u, v))));
                }
            t.Apply();
            return t;
        }

        internal static Material ParticleMaterial(Texture2D texture, bool additive, Color colour, bool twoSided)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { hideFlags = HideFlags.DontSave };
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", additive ? 2 : 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0);
            if (twoSided) m.SetFloat("_Cull", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = additive ? 3100 : 3000;
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", colour);
            return m;
        }

        // ---- the frame

        /// <summary>The playhead is at <paramref name="fightSeconds"/>, the drawn frame <paramref name="drawn"/>: strike what it passed, step the systems, set the lights, lay the blade trails.</summary>
        public void Update(float fightSeconds, FrameBuffer drawn)
        {
            _root.SetActive(On);
            if (!On) return;
            if (_liveOptions != null) Plan.Extend(_source, _liveOptions);
            else if (_growOptions != null && !PlanWhole) Plan.Extend(_source, _growOptions, Plan.GroundFrames + GrowFrames);
            float dt = float.IsNaN(_last) ? float.PositiveInfinity : fightSeconds - _last;
            if (dt < 0f || dt > 0.5f)
            {
                // a seek or a new shot: what was in the air is not this shot's; replay the last moments from the plan
                Clear();
                Replays++;
                Advance(Mathf.Max(-0.001f, fightSeconds - Window), fightSeconds);
            }
            else if (dt > 0f) Advance(_last, fightSeconds);
            _last = fightSeconds;
            _now = fightSeconds;
            Lights(fightSeconds);
            // (the player's Blade trails level, a live fight's only: combatfx.js trails, `level('trail')`; a replay draws them as tuned)
            _trail.Amount = _liveOptions != null ? HitFeelPrefs.Level("trail") : 1f;
            _trail.Update(fightSeconds, drawn);
            // (the marks in ground that keeps them: what the plan has pressed by now, whichever way the playhead went)
            if (Plan.Prints.Count > 0 || _tracks != null) (_tracks ??= new GroundTracks(_root.transform, Places.PlaceDress.For(ShowcaseLooks.PlaceOf(_source)).Tracks)).Show(Plan.Prints, fightSeconds);
        }
        private GroundTracks _tracks;
        /// <summary>Marks drawn on the ground now (the proof reads it).</summary>
        public int Tracked => _tracks != null ? _tracks.Shown : 0;

        /// <summary>The player's Contact sparks level as the sparks read it (combatfx.js burst: `Math.min(1.5, level('sparks'))`): a live fight's only, 1 for a replay.</summary>
        private float SparkAmount => _liveOptions != null ? Mathf.Min(1.5f, HitFeelPrefs.Level("sparks")) : 1f;

        public void Clear()
        {
            foreach (ParticleSystem s in new[] { _clash, _deflect, _flash, _chips, _dust, _clods, _spray, _bits }) { s.Clear(true); s.Simulate(0.0001f, false, true, false); }
            _last = float.NaN;
        }

        public void Destroy()
        {
            ShowcaseSparks.Superseded = false;
            ShowcaseDust.Superseded = false;
            _trail.Destroy();
            _tracks?.Destroy();
            if (_root != null) Object.DestroyImmediate(_root);
            foreach (Object o in new Object[] { _hot, _flashMaterial, _soft, _solid, _dotTexture, _starTexture, _puffTexture, _clodTexture }) if (o != null) Object.DestroyImmediate(o);
        }

        private ParticleSystem[] _all;
        private ParticleSystem[] All => _all ??= new[] { _clash, _deflect, _flash, _chips, _dust, _clods, _spray, _bits };

        private void Step(float seconds)
        {
            if (seconds <= 0f) return;
            foreach (ParticleSystem s in All) if (s.particleCount > 0) s.Simulate(seconds, false, false, false);
        }

        /// <summary>Strike the plan's events in (from, to] in order, the systems stepped between them by the fight's time.</summary>
        private void Advance(float from, float to)
        {
            int b = ImpactPlan.First(Plan.Bursts, x => x.Seconds, from + 1e-6f), g = ImpactPlan.First(Plan.Grounds, x => x.Seconds, from + 1e-6f);
            float cursor = from;
            while (true)
            {
                float tb = b < Plan.Bursts.Count && Plan.Bursts[b].Seconds <= to ? Plan.Bursts[b].Seconds : float.PositiveInfinity;
                float tg = g < Plan.Grounds.Count && Plan.Grounds[g].Seconds <= to ? Plan.Grounds[g].Seconds : float.PositiveInfinity;
                if (float.IsInfinity(tb) && float.IsInfinity(tg)) break;
                if (tb <= tg) { Step(tb - cursor); cursor = tb; Strike(Plan.Bursts[b]); b++; }
                else { Step(tg - cursor); cursor = tg; Ground(Plan.Grounds[g], g); g++; }
            }
            Step(to - cursor);
        }

        // ---- a meeting of weapons

        private void Strike(ImpactPlan.Burst b)
        {
            var rng = _rng0.Reset(b.Event * 7919 + 13);
            float R() => (float)rng.NextDouble();
            if (b.Kind == ImpactPlan.BurstKind.Chips) { Chip(b, rng); Chipped++; return; }
            ImpactRules.SparkSpec spec = b.Kind == ImpactPlan.BurstKind.Deflect ? ImpactRules.Deflect : ImpactRules.Clash;
            ParticleSystem system = b.Kind == ImpactPlan.BurstKind.Deflect ? _deflect : _clash;
            // (combatfx.js burst: none at a sparks level of 0, else the count by it)
            float amount = SparkAmount;
            if (amount <= 0f) return;
            int count = amount == 1f ? b.Count : Mathf.RoundToInt(b.Count * amount);
            // hitfeel.js's tint: how far from white-yellow toward orange the sparks burn
            Color32 hot = Color.Lerp(new Color(1f, 0.95f, 0.8f), new Color(1f, 0.66f, 0.32f), spec.Tint);
            var p = new ParticleSystem.EmitParams { position = b.Point };
            for (int k = 0; k < count; k++)
            {
                // weaponview.js spawnSparks: a random way (a little up), those thrown along the blade's scrape drawn toward it by the cone
                Vector3 d = new Vector3(R() - 0.5f, R() * 0.9f - 0.1f, R() - 0.5f).normalized;
                if (k < b.Thrown) d = (d / Mathf.Max(0.05f, spec.Cone * b.Across) + b.Way).normalized;
                float r1 = R(), r2 = R();
                p.velocity = d * (spec.Speed + r1 * r1 * (b.SpeedMost - spec.Speed));
                p.startLifetime = spec.Life[0] + r2 * r2 * (spec.Life[1] - spec.Life[0]);
                p.startSize = (spec.Width[0] + R() * (spec.Width[1] - spec.Width[0])) * SparkWidth;
                float jitter = 0.9f + 0.1f * R();
                p.startColor = new Color(hot.r / 255f * jitter, hot.g / 255f * jitter, hot.b / 255f * jitter, 1f);
                system.Emit(p, 1);
            }
            // the flash at the meeting (a star, its colour as the page's light, the star bigger than its core)
            Color fc = spec.Flash;
            _flash.Emit(new ParticleSystem.EmitParams
            {
                position = b.Point, velocity = Vector3.zero, startLifetime = spec.FlashSeconds * 1.6f, startSize = b.FlashSize * FlashScale, rotation = R() * 6.28f,
                startColor = new Color(Mathf.Min(1f, fc.r / FlashHot), Mathf.Min(1f, fc.g / FlashHot), Mathf.Min(1f, fc.b / FlashHot), 1f),
            }, 1);
            Struck++;
        }

        /// <summary>weaponview.js spawnSparks with its own numbers (slice V2: the art's burst off steel, artdramaview.js felt): <paramref name="count"/> sparks all round, and the flash.</summary>
        public void Sparks(Vector3 at, int count)
        {
            var rng = _rng1.Reset(Struck * 7919 + count);
            float R() => (float)rng.NextDouble();
            var p = new ParticleSystem.EmitParams { position = at };
            for (int k = 0; k < count; k++)
            {
                Vector3 d = new Vector3(R() - 0.5f, R() * 0.9f - 0.1f, R() - 0.5f).normalized;
                float r1 = R(), r2 = R();
                p.velocity = d * (2f + r1 * r1 * (7f - 2f));
                p.startLifetime = 0.25f + r2 * r2 * (0.85f - 0.25f);
                p.startSize = (0.005f + R() * (0.009f - 0.005f)) * SparkWidth;
                float jitter = 0.9f + 0.1f * R();
                p.startColor = new Color(jitter, 0.95f * jitter, 0.8f * jitter, 1f);
                _clash.Emit(p, 1);
            }
            Color fc = ImpactRules.Clash.Flash;
            _flash.Emit(new ParticleSystem.EmitParams
            {
                position = at, velocity = Vector3.zero, startLifetime = ImpactRules.Clash.FlashSeconds * 1.6f, startSize = (0.08f + Mathf.Min(count, 30) * 0.004f) * FlashScale, rotation = R() * 6.28f,
                startColor = new Color(Mathf.Min(1f, fc.r / FlashHot), Mathf.Min(1f, fc.g / FlashHot), Mathf.Min(1f, fc.b / FlashHot), 1f),
            }, 1);
            Struck++;
        }

        /// <summary>Steel on a board, a haft or lacquer: splinters and flakes thrown off the contact, dull and few (free: the page throws none).</summary>
        private void Chip(ImpactPlan.Burst b, SeedRandom rng)
        {
            float R() => (float)rng.NextDouble();
            var p = new ParticleSystem.EmitParams { position = b.Point };
            for (int k = 0; k < b.Count; k++)
            {
                Vector3 d = new Vector3(R() - 0.5f, R() * 0.8f, R() - 0.5f).normalized;
                p.velocity = d * (0.8f + R() * R() * b.SpeedMost);
                p.startLifetime = 0.25f + 0.55f * R();
                p.startSize = 0.006f + 0.012f * R();
                float tone = R();
                p.startColor = tone < 0.5f ? new Color(0.78f, 0.62f, 0.42f, 1f) : tone < 0.8f ? new Color(0.42f, 0.30f, 0.20f, 1f) : new Color(0.55f, 0.1f, 0.08f, 1f);
                _chips.Emit(p, 1);
            }
        }

        private void Lights(float now)
        {
            // (combatfx.js burst: the light's peak by the sparks level too, none at 0)
            float amount = SparkAmount;
            // the brightest recent flashes light the men: peak * exp(-age / seconds), a hand's breadth above the meeting (combatfx.js)
            float v0 = 0, v1 = 0;
            int i0 = -1, i1 = -1;
            int at = ImpactPlan.First(Plan.Bursts, x => x.Seconds, now - 0.4f);
            for (int i = at; i < Plan.Bursts.Count && Plan.Bursts[i].Seconds <= now; i++)
            {
                ImpactPlan.Burst b = Plan.Bursts[i];
                if (!b.Lit) continue;
                ImpactRules.SparkSpec spec = b.Kind == ImpactPlan.BurstKind.Deflect ? ImpactRules.Deflect : ImpactRules.Clash;
                float v = b.LightPeak * amount * Mathf.Exp(-(now - b.Seconds) / spec.LightSeconds);
                if (v > v0) { v1 = v0; i1 = i0; v0 = v; i0 = i; }
                else if (v > v1) { v1 = v; i1 = i; }
            }
            SetLight(0, i0, v0);
            SetLight(1, i1, v1);
        }

        private void SetLight(int slot, int burst, float value)
        {
            Light l = _lights[slot];
            if (burst < 0 || value < 0.02f) { l.enabled = false; return; }
            ImpactPlan.Burst b = Plan.Bursts[burst];
            ImpactRules.SparkSpec spec = b.Kind == ImpactPlan.BurstKind.Deflect ? ImpactRules.Deflect : ImpactRules.Clash;
            l.enabled = true;
            l.transform.position = b.Point + new Vector3(0, 0.15f, 0);
            l.color = spec.LightColour;
            l.range = spec.LightRange;
            // (no brighter on the ground than the day there: the last blow's flash turned the snow white for metres round)
            float height = l.transform.position.y - ShowcaseDirector.GroundAt(l.transform.position), luma = 0.2126f * l.color.r + 0.7152f * l.color.g + 0.0722f * l.color.b;
            l.intensity = Mathf.Min(value * LightGain, ImpactRules.LightMost(_director.LevelLight, height, luma));
        }

        /// <summary>The light now on (the intensity of the brighter of the two), for the capture's log.</summary>
        public float LightNow => Mathf.Max(_lights[0].enabled ? _lights[0].intensity : 0f, _lights[1].enabled ? _lights[1].intensity : 0f);

        // ---- the ground

        /// <summary>The fords' water (lane 5, round 2: Fx/Water): a ground strike in a ford splashes there instead of raising dust.</summary>
        public static SplashFx Water;

        private void Ground(ImpactPlan.Ground g, int index)
        {
            Grounded++;
            if (Water != null)
            {
                float depth = Water.DepthAt(g.At);
                if (depth > 0f)
                {
                    Water.Strike(g.Seconds, g.At, g.Trail ? g.Strength * 0.35f : g.Strength, depth);
                    return;
                }
            }
            var rng = _rng2.Reset(index * 104729 + 7);
            float R() => (float)rng.NextDouble();
            ShowcaseDust look = _director.Dust;
            // (final: the dust under its own light, ShowcaseDust.Lit: unlit in its albedo it glowed over the lit ground)
            Color tone = look != null ? look.Lit : new Color(0.5f, 0.42f, 0.3f, 0.4f);
            if (Plan.Loose > 0.02f)
            {
                int puffs = g.Trail ? 1 : g.Count;
                float s = g.Trail ? g.Strength : g.Strength * Mathf.Min(1f, 0.6f + 0.2f * g.Weight);
                for (int k = 0; k < puffs; k++)
                {
                    float vx = g.DriftX, vz = g.DriftZ;
                    if (!g.Trail)
                    {
                        float turn = R() * 6.2832f, out_ = ImpactRules.DustThrow * g.Strength * (0.3f + 0.7f * R());
                        vx = Mathf.Cos(turn) * out_ + g.DriftX * 0.25f;
                        vz = Mathf.Sin(turn) * out_ + g.DriftZ * 0.25f;
                    }
                    var p = new ParticleSystem.EmitParams
                    {
                        position = g.At + new Vector3((R() - 0.5f) * 0.12f, 0.04f, (R() - 0.5f) * 0.12f),
                        velocity = new Vector3(vx, ImpactRules.DustUp * (0.3f + 0.7f * s) * (0.6f + 0.4f * R()) * (g.Settles ? ImpactRules.SettleRise : 1f), vz),
                        startSize = ImpactRules.Mix(g.Settles ? ImpactRules.SettleSize : ImpactRules.DustSize, s) * (0.75f + 0.5f * R()) * (g.Settles ? 1f : DustWide),
                        startLifetime = ImpactRules.Mix(g.Settles ? ImpactRules.SettleLife : ImpactRules.DustLife, s) * (0.8f + 0.4f * R()) * (g.Settles ? 1f : DustLong),
                        rotation = R() * 6.28f,
                    };
                    float alpha = Mathf.Min(0.6f, ImpactRules.Mix(ImpactRules.DustThick, s) * Plan.Loose * DustBoost * DustGain);
                    if (g.Settles) alpha *= ImpactRules.SettleThick(s);
                    p.startColor = new Color(tone.r, tone.g, tone.b, alpha);
                    _dust.Emit(p, 1);
                }
            }
            // free: soft ground in the wet (mud: the reference's trodden mud) throws dark clods and brown spray where a part comes down hard
            if (!g.Trail && Plan.Wet > 0.05f)
            {
                int clods = Mathf.FloorToInt(g.Count * Plan.Wet * 2.4f + 0.5f);
                for (int k = 0; k < clods; k++)
                {
                    float turn = R() * 6.2832f, out_ = (0.5f + 2.2f * g.Strength) * (0.3f + 0.7f * R());
                    float up = (1.4f + 3.2f * g.Strength) * (0.4f + 0.6f * R());
                    float land = 2f * up / 9.81f + 0.05f;
                    float shade = 0.7f + 0.5f * R();
                    _clods.Emit(new ParticleSystem.EmitParams
                    {
                        position = g.At + new Vector3(0, 0.05f, 0),
                        velocity = new Vector3(Mathf.Cos(turn) * out_ + g.DriftX * 0.2f, up, Mathf.Sin(turn) * out_ + g.DriftZ * 0.2f),
                        startLifetime = land, startSize = 0.005f + 0.014f * R() * R() * (0.5f + g.Strength),
                        startColor = new Color(0.26f * shade, 0.19f * shade, 0.13f * shade, 1f),
                    }, 1);
                }
                int spray = Mathf.FloorToInt(g.Count * Plan.Wet * 3f + 0.5f);
                for (int k = 0; k < spray; k++)
                {
                    float turn = R() * 6.2832f, out_ = (0.8f + 2.8f * g.Strength) * (0.3f + 0.7f * R());
                    float up = (1.0f + 2.4f * g.Strength) * (0.4f + 0.6f * R());
                    _spray.Emit(new ParticleSystem.EmitParams
                    {
                        position = g.At + new Vector3(0, 0.05f, 0),
                        velocity = new Vector3(Mathf.Cos(turn) * out_, up, Mathf.Sin(turn) * out_),
                        startLifetime = 2f * up / 9.81f, startSize = 0.006f + 0.008f * R(),
                        startColor = new Color(0.45f * tone.r / 0.5f, 0.37f * tone.g / 0.42f, 0.28f * tone.b / 0.3f, 0.85f),
                    }, 1);
                }
            }
            // free: grass, litter and seeds knocked up where a part comes down hard on the open ground (the director's seeds' colours)
            ShowcaseDust seeds = _director.Dust;
            if (!g.Trail && g.Strength > 0.15f && ShowcaseDirector.OpenAir && seeds != null && seeds.Seeds)
            {
                int bits = Mathf.FloorToInt(g.Count * 1.6f);
                for (int k = 0; k < bits; k++)
                {
                    float turn = R() * 6.2832f, out_ = (0.3f + 1.4f * g.Strength) * R();
                    _bits.Emit(new ParticleSystem.EmitParams
                    {
                        position = g.At + new Vector3((R() - 0.5f) * 0.2f, 0.08f, (R() - 0.5f) * 0.2f),
                        velocity = new Vector3(Mathf.Cos(turn) * out_, 0.8f + 2.2f * g.Strength * R(), Mathf.Sin(turn) * out_),
                        startLifetime = 0.9f + 1.5f * R(), startSize = 0.004f + 0.008f * R(),
                        startColor = seeds.Shade(Color.Lerp(seeds.SeedColour, seeds.SeedColour2, R())),
                    }, 1);
                }
            }
        }

        // ---- the camera's feel

        /// <summary>
        /// The hit's feel on the camera (src/hitfeelview.js apply), after the cut placed it: the jolt along the blow, a damped swing, and the lens narrowed. Not in the establishing shot
        /// or the wide end, which are no part of the fight's blows.
        /// </summary>
        public void ApplyFeel(Camera camera, CutCamera c)
        {
            Jolt = Vector3.zero;
            Narrow = 0f;
            if (!On || _cut == null || c.Shot < 0 || c.Shot >= _cut.Shots.Count) return;
            if (c.Shot == 0 || c.Kind == CutKind.Crane || c.Kind == CutKind.IntoSun || c.Kind == CutKind.WideEnd) return;
            Plan.Feel(_now, _cut.Shots[c.Shot].Speed, out Vector3 jolt, out float narrow);
            camera.transform.position += jolt;
            camera.fieldOfView = Mathf.Max(5f, c.Fov - narrow);
            Jolt = jolt;
            Narrow = narrow;
        }

        /// <summary>The live fight's feel on the camera (hitfeel.js offset and fov, in real seconds): the jolt along the blow and the lens narrowed, after the camera is placed.</summary>
        public void ApplyLiveFeel(Camera camera, double realNow)
        {
            Jolt = Vector3.zero;
            Narrow = 0f;
            if (!On) return;
            Plan.FeelLive(_now, realNow, out Vector3 jolt, out float narrow, HitFeelPrefs.Level("kick"), HitFeelPrefs.Level("fov"));
            camera.transform.position += jolt;
            camera.fieldOfView = Mathf.Max(5f, camera.fieldOfView - narrow);
            Jolt = jolt;
            Narrow = narrow;
        }

        public Vector3 Jolt;
        public float Narrow;
    }
}
