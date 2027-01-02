using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// Rain and snow round the camera (lane 5, the weather hooks): one ParticleSystem each with URP's particle shader, emitted in a box over the camera that moves
    /// with it (world space, so what is falling stays where it fell), the count the quality step's. Rain: thin streaks stretched by their fall, pale and see-through.
    /// Snow: soft flakes that drift with the wind and flutter (the noise module). The plan comes from the place's own weather (<see cref="WeatherRules.Plan"/>),
    /// or a forced one (a capture, a level). Stepped by the fight's time; a seek fills the box again at once.
    /// </summary>
    public sealed class WeatherFx
    {
        private const float Box = 34f, Above = 14f;
        private readonly GameObject _root;
        private readonly ParticleSystem _rain, _snow;
        private readonly Material _rainMaterial, _snowMaterial, _softMaterial;
        private readonly Texture2D _streak, _flake, _soft;

        /// <summary>
        /// The snow's depth (12-24): three more layers of the one fall round the main one, each a share of the plan's count, all in the plan's one wind. Near: small
        /// flakes thick in the few metres before the lens, where the main box's fall is a flake or two a cubic metre. Big: a few large soft flakes by the lens, out of
        /// its focus. Far: many small ones out to ninety metres, that stand as the grain of the air over the far ground. Any snow weather on any place takes them.
        /// </summary>
        public static float NearShare = 1.5f, BigShare = 0.1f, FarShare = 1.5f;
        /// <summary>A heavy snow's flakes before the lens, times the common snow's count; and a flake's light by night, a share of the day's white.</summary>
        public static float HeavyClose = 2.2f, NightLight = 0.75f;
        /// <summary>
        /// (12-25, The Last Night) By night a flake is laid as light ADDED to what is behind it, not as a grey disc over it. A flake is lit by what lights the snow it
        /// falls on, so it can never be darker than that snow: drawn as a disc of one grey, it was right against the black sky only when dark, and then stood as black
        /// dots on every lit yard. Added, the same small light is a faint grey point before the dark and a shade paler than the ground before the snow. Off: every
        /// battle's night as it was (a town's lamps on the flakes, <see cref="NightLight"/> of white). A place's night sets it and puts it back.
        /// </summary>
        public static bool NightAdded;
        private Material _snowAdded, _softAdded;
        private static Color Lit(in WeatherPlan plan, float alpha) => plan.Night ? new Color(NightLight * 0.92f, NightLight * 0.96f, NightLight * 1.08f, alpha) : new Color(1f, 1f, 1f, alpha);
        /// <summary>The layers' flakes: size (m, least and most) and how see-through.</summary>
        public static float NearSize = 0.014f, NearSizeMost = 0.03f, BigSize = 0.045f, BigSizeMost = 0.08f, FarSize = 0.06f, FarSizeMost = 0.09f;
        public static float NearAlpha = 0.9f, BigAlpha = 0.45f, FarAlpha = 0.8f;
        private sealed class Layer
        {
            public ParticleSystem System;
            /// <summary>The box (m across, m high), its middle ahead of the camera and above its eye, the flakes' life (s).</summary>
            public float Across, High, Ahead, Up, Life;
        }
        private readonly Layer _near, _big, _far, _curtain;
        /// <summary>The storm's rain curtains: how many at its height, a sheet's width and height (m), how see-through, its life (s) and its speed down the wind (m/s). FIRST VALUES, not seen.</summary>
        public static float CurtainCount = 26f, CurtainWide = 22f, CurtainHigh = 34f, CurtainAlpha = 0.45f, CurtainSpeed = 9f;
        private const float CurtainLife = 10f;
        private int _curtains;
        private readonly Layer[] _depth;
        private readonly ParticleSystem[] _falling;
        private Vector3 _wind;
        private WeatherPlan _plan;
        private float _last = float.NaN;
        private Vector3 _eye;
        public bool On = true;
        public WeatherPlan Plan => _plan;
        /// <summary>Drops or flakes in the air now (the proof reads it).</summary>
        public int Now => (_rain != null ? _rain.particleCount : 0) + (_snow != null ? _snow.particleCount : 0);
        /// <summary>Flakes of the snow's depth in the air now (near, by the lens, far).</summary>
        public int Deep => _near.System.particleCount + _big.System.particleCount + _far.System.particleCount;

        /// <summary>A weather put on every place (a capture's <c>-weather rain|snow</c>; null: each place's own).</summary>
        public static string Forced;

        public WeatherFx(Transform parent)
        {
            _root = new GameObject("Weather") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            _streak = ImpactFx.Bake(32, (x, y) => Mathf.Clamp01(1f - Mathf.Abs(x) * 1.6f) * Mathf.Clamp01(1f - y * y));
            _flake = ImpactFx.Bake(32, (x, y) => { float d = Mathf.Sqrt(x * x + y * y); float a = Mathf.Clamp01(1f - d); return a * a * (3f - 2f * a); });
            _rainMaterial = ImpactFx.ParticleMaterial(_streak, false, new Color(0.8f, 0.84f, 0.9f, 0.45f), false);
            _snowMaterial = ImpactFx.ParticleMaterial(_flake, false, new Color(0.96f, 0.97f, 1f, 0.9f), false);
            _rain = Make("Rain", _rainMaterial, ParticleSystemRenderMode.Stretch);
            var r = _rain.GetComponent<ParticleSystemRenderer>();
            r.velocityScale = 0.045f;
            r.lengthScale = 1f;
            _snow = Make("Snow", _snowMaterial, ParticleSystemRenderMode.Billboard);
            // (a flake by the lens is out of its focus: never the flat disc its nearness would make of it)
            _snow.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.005f;
            var noise = _snow.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.3f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            _soft = ImpactFx.Bake(48, (x, y) => Mathf.Exp(-(x * x + y * y) * 3.2f) * Mathf.Clamp01(1.6f - 1.6f * Mathf.Sqrt(x * x + y * y)));
            _softMaterial = ImpactFx.ParticleMaterial(_soft, false, new Color(0.96f, 0.97f, 1f, 1f), false);
            _near = Depth("Snow near", _snowMaterial, 12f, 6f, 4.5f, 2.6f, 5f, 0.012f, 0.6f);
            _big = Depth("Snow by the lens", _softMaterial, 6f, 4.5f, 2.2f, 1.8f, 4.5f, 0.05f, 0.45f);
            _far = Depth("Snow far", _snowMaterial, 90f, 30f, 42f, 9f, 10f, 0.004f, 0f);
            _depth = new[] { _near, _big, _far };
            // (12-25, the storm: the rain in curtains one sees coming over the field: tall soft sheets far out, driven by the wind, thick in the squalls)
            _curtain = Depth("Rain curtains", _softMaterial, 160f, 4f, 60f, 14f, CurtainLife, 3f, 0f);
            var sheets = _curtain.System.GetComponent<ParticleSystemRenderer>();
            sheets.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            _falling = new[] { _rain, _snow, _near.System, _big.System, _far.System };
        }

        /// <summary>A layer of the snow's depth: flakes born anywhere in its box (they fade in and out, so none pops), falling and drifting as the main fall's.</summary>
        private Layer Depth(string name, Material material, float across, float high, float ahead, float up, float life, float mostOnScreen, float flutter)
        {
            ParticleSystem s = Make(name, material, ParticleSystemRenderMode.Billboard);
            var shape = s.shape;
            shape.scale = new Vector3(across, high, across);
            shape.position = Vector3.zero;
            s.GetComponent<ParticleSystemRenderer>().maxParticleSize = mostOnScreen;
            var noise = s.noise;
            noise.enabled = flutter > 0f;
            noise.strength = flutter;
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.3f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var fade = s.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.14f), new GradientAlphaKey(1f, 0.84f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(g);
            return new Layer { System = s, Across = across, High = high, Ahead = ahead, Up = up, Life = life };
        }

        private ParticleSystem Make(string name, Material material, ParticleSystemRenderMode mode)
        {
            var o = new GameObject(name) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_root.transform, false);
            var s = o.AddComponent<ParticleSystem>();
            s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            // (12-24: its own fixed seed: a fight wound back and played again fills the air the same way each time)
            s.useAutoRandomSeed = false;
            s.randomSeed = (uint)(name.GetHashCode() & 0x7fffffff) + 17u;
            var main = s.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 5f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            var shape = s.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(Box, 0.5f, Box);
            shape.position = new Vector3(0f, Above, 0f);
            var emission = s.emission;
            emission.enabled = true;
            var rend = o.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = material;
            rend.renderMode = mode;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return s;
        }

        /// <summary>
        /// The weather for <paramref name="place"/>: the one weather's fall and wind as the place is drawn (its own weather, a level's, or a preset's: PlaceLookApplier's
        /// resolved data), or the forced fall (a capture's) in the place's wind. No place builds a fall of its own.
        /// </summary>
        public static WeatherPlan PlanFor(string place)
        {
            WeatherPlan plan = Falling(place);
            // (cold: snow in the air or on the ground, or a place of the snow family whatever its day)
            Places.ResolvedLook look = string.IsNullOrEmpty(place) ? null : Places.PlaceLookApplier.Resolve(place);
            plan.Night = look?.Data != null && look.Data.Night;
            plan.Cold = plan.Fall == FallKind.Snow || (look?.Data != null && look.Data.Snow > 0.2) || (look != null && look.Family == Places.PlaceFamilies.Snow);
            return plan;
        }

        private static WeatherPlan Falling(string place)
        {
            int most = ShowcaseQuality.Spec.WeatherMost;
            Places.PlaceData d = string.IsNullOrEmpty(place) && string.IsNullOrEmpty(Forced) ? null : Places.PlaceLookApplier.Resolve(place)?.Data;
            Hacs.Viewer.Env.EnvWind w = d?.Wind;
            // (a forced fall with no place's wind: the capture's breeze, as it was)
            if (!string.IsNullOrEmpty(Forced)) return w != null && w.Speed > 0 ? WeatherRules.Plan(Forced, 1.0, w.X, w.Z, Mathf.Min(1f, (float)w.Speed), most) : WeatherRules.Plan(Forced, 1.0, 0.6, 0.3, 1.0, most);
            if (d == null) return default;
            string fall = d.FallKind ?? d.Weather?.FallKind;
            return WeatherRules.Plan(fall, d.FallShare ?? d.Weather?.FallShare, w != null ? w.X : 0, w != null ? w.Z : 0, w != null ? w.Speed : 0, most, w != null ? w.Gust : 0);
        }

        private static readonly int RainId = Shader.PropertyToID("_HacsRain");

        /// <summary>Set the weather (at a fight's opening, a look change, a forced weather).</summary>
        public void Set(WeatherPlan plan)
        {
            _plan = plan;
            // (the meadow's variants: the rain's rings on standing water, Water.shader's _Rings)
            Shader.SetGlobalFloat(RainId, plan.Fall == FallKind.Rain ? Mathf.Clamp01(plan.Share) : 0f);
            Configure(_rain, plan.Fall == FallKind.Rain ? plan : default, FallKind.Rain);
            // (ash falls as the snow's flakes do, slower, grey and fewer)
            bool flakes = plan.Fall == FallKind.Snow || plan.Fall == FallKind.Ash;
            Configure(_snow, flakes ? plan : default, plan.Fall == FallKind.Ash ? FallKind.Ash : FallKind.Snow);
            var flakeMain = _snow.main;
            flakeMain.startColor = plan.Fall == FallKind.Ash ? new Color(0.42f, 0.4f, 0.38f, 0.85f) : Lit(plan, 1f);
            bool added = plan.Night && NightAdded && plan.Fall == FallKind.Snow;
            if (added && _snowAdded == null)
            {
                _snowAdded = ImpactFx.ParticleMaterial(_flake, true, new Color(0.96f, 0.97f, 1f, 0.9f), false);
                _softAdded = ImpactFx.ParticleMaterial(_soft, true, new Color(0.96f, 0.97f, 1f, 1f), false);
            }
            _snow.GetComponent<ParticleSystemRenderer>().sharedMaterial = added ? _snowAdded : _snowMaterial;
            _near.System.GetComponent<ParticleSystemRenderer>().sharedMaterial = added ? _snowAdded : _snowMaterial;
            _far.System.GetComponent<ParticleSystemRenderer>().sharedMaterial = added ? _snowAdded : _snowMaterial;
            _big.System.GetComponent<ParticleSystemRenderer>().sharedMaterial = added ? _softAdded : _softMaterial;
            // (the snow's depth: snow only; ash keeps its one thin fall)
            bool snow = plan.Fall == FallKind.Snow;
            // (a heavy snow is thicker in the depth of the air; at the lens itself twice the common snow is enough)
            float close = plan.Thick > 1f ? HeavyClose / plan.Thick : 1f;
            Deepen(_near, snow ? plan : default, NearShare * close, NearSize, NearSizeMost, NearAlpha);
            Deepen(_big, snow ? plan : default, BigShare * close, BigSize, BigSizeMost, BigAlpha);
            Deepen(_far, snow ? plan : default, FarShare, FarSize, FarSizeMost, FarAlpha);
            _wind = plan.Wind;
            _last = float.NaN;
            _swell = -2f; _slant = 1f; _curtains = 0;
        }

        private static void Configure(ParticleSystem s, WeatherPlan plan, FallKind kind)
        {
            var (speed, size, life) = WeatherRules.Body(kind);
            var main = s.main;
            main.maxParticles = Mathf.Max(1, plan.Count);
            main.startLifetime = life;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.3f);
            var emission = s.emission;
            emission.rateOverTime = plan.Count > 0 ? plan.Count / life : 0f;
            var v = s.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            // (all three in the same mode, two constants: Unity refuses a mix)
            v.x = new ParticleSystem.MinMaxCurve(plan.Wind.x * 0.8f, plan.Wind.x * 1.2f);
            v.y = new ParticleSystem.MinMaxCurve(-speed * 1.05f, -speed * 0.9f);
            v.z = new ParticleSystem.MinMaxCurve(plan.Wind.z * 0.8f, plan.Wind.z * 1.2f);
            // (12-25: rain by night is seen only where a light catches it: its streaks a share of the day's pale white, or they stand as bright bars over a dark land)
            if (kind == FallKind.Rain) main.startColor = plan.Night && RainNight < 1f ? new Color(RainNight * 0.9f, RainNight * 0.95f, RainNight * 1.1f, 1f) : Color.white;
            if (plan.Count == 0) s.Clear(true);
        }

        /// <summary>A rain streak's light by night, a share of the day's (1: as by day, every battle's; a story's black night sets its own and puts it back).</summary>
        public static float RainNight = 1f;
        /// <summary>(the coordinator, 12-25 evening: "pillars of light standing on the houses... if it cannot be that yet, take it out") The far curtains of rain:
        /// off. They are pale sheets added to the picture; a curtain is darker than the lit sky behind it and paler than the hills, broad, slanting, without an
        /// edge below, which a sheet that only adds light cannot be.</summary>
        public static bool Curtains = false;
        /// <summary>(seen live 12-25 evening) A storm's rain by night at most this share of the day's white: at 1 the streaks stood as white bars over a black land.</summary>
        public static float StormRainNight = 0.4f;

        /// <summary>Whether a lens at this point of the world stands under a roof, so that nothing falls before it (null: the open air everywhere, every battle's; a story's place with rooms sets its own and puts it back).</summary>
        public static System.Func<Vector3, bool> Sheltered;

        private static void Deepen(Layer layer, WeatherPlan plan, float share, float size, float sizeMost, float alpha)
        {
            ParticleSystem s = layer.System;
            int count = Mathf.RoundToInt(plan.Count * share);
            float speed = WeatherRules.Body(FallKind.Snow).speed;
            var main = s.main;
            main.maxParticles = Mathf.Max(1, count);
            main.startLifetime = layer.Life;
            main.startSize = new ParticleSystem.MinMaxCurve(size, sizeMost);
            main.startColor = Lit(plan, alpha);
            var emission = s.emission;
            emission.rateOverTime = count > 0 ? count / layer.Life : 0f;
            var v = s.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(plan.Wind.x * 0.8f, plan.Wind.x * 1.2f);
            v.y = new ParticleSystem.MinMaxCurve(-speed * 1.05f, -speed * 0.8f);
            v.z = new ParticleSystem.MinMaxCurve(plan.Wind.z * 0.8f, plan.Wind.z * 1.2f);
            if (count == 0) s.Clear(true);
        }

        /// <summary>The rain's least share in a storm's lull, and how many times the wind pushes the fall at its height (the rain slanting in the squalls).</summary>
        public static float StormRainLeast = 0.25f, StormSlant = 3f, StormFine = 2.5f, StormRainLight = 0.35f;
        private float _slant = 1f, _swell = -1f;

        /// <summary>(12-25) A storm's strength now, 0..1 (Places.StormCourse.Strength; under 0: no storm, the plan's even fall): the rain thinner in its lulls and
        /// thick in its squalls, slanting with the wind at its height.</summary>
        public void Storm(float strength)
        {
            float swell = strength < 0f ? -1f : Mathf.Round(Mathf.Clamp01(strength) * 20f) / 20f;
            if (swell == _swell) return;
            _swell = swell;
            _slant = swell < 0f ? 1f : Mathf.Lerp(1f, StormSlant, swell);
            {
                // (seen 12-25: none showed. At the storm's start its strength is low and the square of it left two faint sheets: now a third of them always, the
                // rest with the squalls, and each three times as dense)
                _curtains = !Curtains || swell < 0f || _plan.Fall != FallKind.Rain ? 0 : Mathf.RoundToInt(CurtainCount * (0.35f + 0.65f * swell));
                ParticleSystem c = _curtain.System;
                var cm = c.main;
                cm.maxParticles = Mathf.Max(1, _curtains);
                cm.startLifetime = CurtainLife;
                cm.startSize3D = true;
                cm.startSizeX = new ParticleSystem.MinMaxCurve(CurtainWide * 0.6f, CurtainWide * 1.4f);
                cm.startSizeY = new ParticleSystem.MinMaxCurve(CurtainHigh * 0.8f, CurtainHigh * 1.2f);
                cm.startSizeZ = 1f;
                float lit = _plan.Night ? Mathf.Min(RainNight, 0.3f) : 0.62f;
                cm.startColor = new Color(lit * 0.92f, lit * 0.96f, lit * 1.04f, CurtainAlpha);
                var ce = c.emission;
                ce.rateOverTime = _curtains > 0 ? _curtains / CurtainLife : 0f;
                Vector3 way = _plan.Wind.sqrMagnitude > 1e-6f ? _plan.Wind.normalized : new Vector3(1f, 0f, 0f);
                var cv = c.velocityOverLifetime;
                cv.enabled = true;
                cv.space = ParticleSystemSimulationSpace.World;
                cv.x = new ParticleSystem.MinMaxCurve(way.x * CurtainSpeed * 0.8f, way.x * CurtainSpeed * 1.2f);
                cv.y = new ParticleSystem.MinMaxCurve(-0.5f, -0.4f);
                cv.z = new ParticleSystem.MinMaxCurve(way.z * CurtainSpeed * 0.8f, way.z * CurtainSpeed * 1.2f);
                if (_curtains == 0) c.Clear(true);
            }
            if (_plan.Fall != FallKind.Rain || _plan.Count <= 0) return;
            float now = swell < 0f ? 1f : Mathf.Lerp(StormRainLeast, 1f, swell);
            // (12-25, the coordinator: many fine, faint streaks in gusts, the bars at half their width and a third of their brightness: StormFine times as many)
            {
                var (_, size, life) = WeatherRules.Body(FallKind.Rain);
                var rm = _rain.main;
                float fine = swell < 0f ? 1f : StormFine, lit = _plan.Night ? Mathf.Min(RainNight, swell < 0f ? 1f : StormRainNight) : 1f, faint = swell < 0f ? 1f : StormRainLight;
                rm.maxParticles = Mathf.Max(1, Mathf.RoundToInt(_plan.Count * fine));
                rm.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f / (swell < 0f ? 1f : 2f), size * 1.3f / (swell < 0f ? 1f : 2f));
                rm.startColor = _plan.Night && lit < 1f ? new Color(lit * 0.9f, lit * 0.95f, lit * 1.1f, faint) : new Color(1f, 1f, 1f, faint);
                now *= fine;
                _ = life;
            }
            var emission = _rain.emission;
            emission.rateOverTime = _plan.Count / WeatherRules.Body(FallKind.Rain).life * now;
            // (the rain falling now, for the rings on standing water and for wet men: _HacsRain)
            Shader.SetGlobalFloat(RainId, Mathf.Clamp01(_plan.Share) * now / (swell < 0f ? 1f : StormFine));
        }

        /// <summary>The wind on everything falling, now: the plan's, gusting and turning as the cloth's air does (<see cref="WeatherRules.WindAt"/>).</summary>
        private void Blow(Vector3 wind)
        {
            if ((wind - _wind).sqrMagnitude < 1e-4f) return;
            _wind = wind;
            foreach (ParticleSystem s in _falling)
            {
                if (s.main.maxParticles <= 1) continue;
                var v = s.velocityOverLifetime;
                v.x = new ParticleSystem.MinMaxCurve(wind.x * 0.8f, wind.x * 1.2f);
                v.z = new ParticleSystem.MinMaxCurve(wind.z * 0.8f, wind.z * 1.2f);
            }
        }

        /// <summary>The fight's playhead at <paramref name="seconds"/> and the camera: move the box over it and step the fall.</summary>
        public void Update(float seconds, Camera camera)
        {
            // (under a roof nothing falls: the box follows the lens, and a lens in a vaulted room had the rain in the room with it)
            bool dry = camera != null && Sheltered != null && Sheltered(camera.transform.position);
            _root.SetActive(On && _plan.Count > 0 && !dry);
            if (dry) { _last = float.NaN; return; }
            if (!On || _plan.Count == 0 || camera == null) return;
            Vector3 at = camera.transform.position + camera.transform.forward * (Box * 0.3f);
            _root.transform.position = new Vector3(at.x, camera.transform.position.y - 2f, at.z);
            float dt = float.IsNaN(_last) ? float.PositiveInfinity : seconds - _last;
            ParticleSystem s = _plan.Fall == FallKind.Rain ? _rain : _snow;
            Blow(WeatherRules.WindAt(_plan, seconds) * _slant);
            // (a seek, or the camera set elsewhere: the flakes fall in the world, and stay where the lens had been, the air before the new one empty)
            float jump = float.IsNaN(_last) ? 0f : (camera.transform.position - _eye).magnitude;
            bool fill = dt < 0f || dt > 0.5f || jump > 3f;
            _eye = camera.transform.position;
            if (fill)
            {
                // (a seek or a new shot: fill the box as if it had been falling a while)
                s.Clear(true);
                s.Simulate(WeatherRules.Body(_plan.Fall).life, false, true, false);
            }
            else if (dt > 0f) s.Simulate(dt, false, false, false);
            if (_curtains > 0)
            {
                Vector3 way = _plan.Wind.sqrMagnitude > 1e-6f ? _plan.Wind.normalized : new Vector3(1f, 0f, 0f);
                Vector3 flat = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                _curtain.System.transform.position = camera.transform.position + flat * _curtain.Ahead + Vector3.up * _curtain.Up - way * (CurtainSpeed * CurtainLife * 0.5f);
                if (fill) { _curtain.System.Clear(true); _curtain.System.Simulate(CurtainLife, false, true, false); }
                else if (dt > 0f) _curtain.System.Simulate(dt, false, false, false);
            }
            if (_plan.Fall == FallKind.Snow)
            {
                Vector3 eye = camera.transform.position, ahead = camera.transform.forward;
                foreach (Layer layer in _depth)
                {
                    if (layer.System.main.maxParticles <= 1) continue;
                    // (the box before the lens, lifted by half the flakes' fall and set back up the wind by half their drift, so what is in it now is before the lens)
                    float fall = WeatherRules.Body(FallKind.Snow).speed * layer.Life * 0.5f;
                    layer.System.transform.position = eye + ahead * layer.Ahead + Vector3.up * (layer.Up + fall * 0.5f) - _wind * (layer.Life * 0.5f);
                    if (fill) { layer.System.Clear(true); layer.System.Simulate(layer.Life, false, true, false); }
                    else if (dt > 0f) layer.System.Simulate(dt, false, false, false);
                }
            }
            _last = seconds;
        }

        public void Destroy()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            foreach (Object o in new Object[] { _rainMaterial, _snowMaterial, _softMaterial, _snowAdded, _softAdded, _streak, _flake, _soft }) if (o != null) Object.DestroyImmediate(o);
        }
    }
}
