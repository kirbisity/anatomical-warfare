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
        private readonly Material _rainMaterial, _snowMaterial;
        private readonly Texture2D _streak, _flake;
        private WeatherPlan _plan;
        private float _last = float.NaN;
        public bool On = true;
        public WeatherPlan Plan => _plan;
        /// <summary>Drops or flakes in the air now (the proof reads it).</summary>
        public int Now => (_rain != null ? _rain.particleCount : 0) + (_snow != null ? _snow.particleCount : 0);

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
        }

        private ParticleSystem Make(string name, Material material, ParticleSystemRenderMode mode)
        {
            var o = new GameObject(name) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_root.transform, false);
            var s = o.AddComponent<ParticleSystem>();
            s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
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
            int most = ShowcaseQuality.Spec.WeatherMost;
            Places.PlaceData d = string.IsNullOrEmpty(place) && string.IsNullOrEmpty(Forced) ? null : Places.PlaceLookApplier.Resolve(place)?.Data;
            Hacs.Viewer.Env.EnvWind w = d?.Wind;
            // (a forced fall with no place's wind: the capture's breeze, as it was)
            if (!string.IsNullOrEmpty(Forced)) return w != null && w.Speed > 0 ? WeatherRules.Plan(Forced, 1.0, w.X, w.Z, Mathf.Min(1f, (float)w.Speed), most) : WeatherRules.Plan(Forced, 1.0, 0.6, 0.3, 1.0, most);
            if (d == null) return default;
            string fall = d.FallKind ?? d.Weather?.FallKind;
            return WeatherRules.Plan(fall, d.FallShare ?? d.Weather?.FallShare, w != null ? w.X : 0, w != null ? w.Z : 0, w != null ? w.Speed : 0, most);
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
            flakeMain.startColor = plan.Fall == FallKind.Ash ? new Color(0.42f, 0.4f, 0.38f, 0.85f) : Color.white;
            _last = float.NaN;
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
            if (plan.Count == 0) s.Clear(true);
        }

        /// <summary>The fight's playhead at <paramref name="seconds"/> and the camera: move the box over it and step the fall.</summary>
        public void Update(float seconds, Camera camera)
        {
            _root.SetActive(On && _plan.Count > 0);
            if (!On || _plan.Count == 0 || camera == null) return;
            Vector3 at = camera.transform.position + camera.transform.forward * (Box * 0.3f);
            _root.transform.position = new Vector3(at.x, camera.transform.position.y - 2f, at.z);
            float dt = float.IsNaN(_last) ? float.PositiveInfinity : seconds - _last;
            ParticleSystem s = _plan.Fall == FallKind.Rain ? _rain : _snow;
            if (dt < 0f || dt > 0.5f)
            {
                // (a seek or a new shot: fill the box as if it had been falling a while)
                s.Clear(true);
                s.Simulate(WeatherRules.Body(_plan.Fall).life, false, true, false);
            }
            else if (dt > 0f) s.Simulate(dt, false, false, false);
            _last = seconds;
        }

        public void Destroy()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            foreach (Object o in new Object[] { _rainMaterial, _snowMaterial, _streak, _flake }) if (o != null) Object.DestroyImmediate(o);
        }
    }
}
