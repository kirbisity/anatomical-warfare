using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// The look's quality step put on the showcase (lane 5, first pass): the URP asset (MSAA, render scale, the sun's shadow map, cascades and their splits, a shadow
    /// reach that follows the battle camera), the sun's soft shadow filter, a post Volume of its own over the look's (bloom kept subtle, the vignette light, the grain
    /// thinned), the switches it gates (SSAO, motion blur, the volumetric march) and the effects' particle budget. The URP asset's own values are kept and put back
    /// by <see cref="Restore"/>.
    /// </summary>
    public sealed class ShowcaseQuality
    {
        /// <summary>The step and the switches in force (set by <see cref="Choose"/>; a capture may set them before the showcase begins).</summary>
        public static QualityChoice Choice = Choose();
        public static QualitySpec Spec => QualityRules.For(Choice.Quality);
        /// <summary>The effects' particles times this (<see cref="QualitySpec.Particles"/>).</summary>
        public static float Particles => Spec.Particles;

        private readonly GameObject _object;
        private readonly Volume _volume;
        private readonly Bloom _bloom;
        private readonly Vignette _vignette;
        private readonly FilmGrain _grain;
        // (Phone Low: the look's other post turned off over it)
        private readonly DepthOfField _dof;
        private readonly MotionBlur _blur;
        private readonly ChromaticAberration _chromatic;
        private readonly LensDistortion _lens;
        private readonly PaniniProjection _panini;
        private UpscalingFilterSelection? _ownFilter;
        private UniversalRenderPipelineAsset _urp;
        private (int res, float scale, float split2, Vector2 split3, Vector3 split4)? _own;
        private DynamicScale _dynamic;
        private float _reachShown = -1f;
        /// <summary>The shadow reach and the render scale put on last (the reports read them).</summary>
        public float Reach => _reachShown;
        public float Scale => _urp != null ? _urp.renderScale : 1f;

        /// <summary>The player's choice: the command line's <c>-lookQuality low|medium|high</c>, else the prefs (<see cref="QualityRules.QualityKey"/>), else the tier's default.</summary>
        public static QualityChoice Choose()
        {
            bool phone = Application.isMobilePlatform || Places.PlaceLookApplier.Tier == Places.PlaceTier.Phone && !Places.PlaceLookApplier.LoweredForPicture;
            QualityChoice c = QualityRules.Choose(Pref, phone);
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            // (a player's PC on auto: the step its card is guessed at, or the fights have taken it to; a measured or filmed run keeps the high one)
            bool slow = Array.IndexOf(args, global::Hacs.Prefs.AutoQuality.SlowArg) >= 0;
            if (slow) { c.Quality = LookQuality.High; c.GradingOnly = false; c.Auto = true; }
            else if (!phone && !c.FromPrefs && !Application.isEditor && global::Hacs.Prefs.PlayersRun.Now && Array.IndexOf(args, "-lookQuality") < 0)
            {
                QualityRules.Parse(AutoNow(), out c.Quality);
                c.Auto = true;
            }
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-lookQuality" && QualityRules.Parse(args[i + 1], out LookQuality q)) { c.Quality = q; c.FromPrefs = false; c.GradingOnly = QualityRules.IsPhoneLow(args[i + 1]); }
            return c;
        }

        /// <summary>The step "auto" stands at on this PC: "high", "medium" or "low".</summary>
        public static string AutoNow() => AutoKept().Step;

        /// <summary>Where auto stands, as a fight's measure takes it up.</summary>
        public static global::Hacs.Prefs.AutoQuality.Watch AutoKept() => new global::Hacs.Prefs.AutoQuality.Watch(PlayerPrefs.GetString(global::Hacs.Prefs.PrefKeys.QualityAuto, ""),
            global::Hacs.Prefs.AutoQuality.Guess(SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize));

        private static string Pref(string key)
        {
            if (!PlayerPrefs.HasKey(key)) return null;
            string s = PlayerPrefs.GetString(key, null);
            if (!string.IsNullOrEmpty(s)) return s;
            return PlayerPrefs.GetInt(key, 0).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        public ShowcaseQuality(Transform parent)
        {
            _object = new GameObject("Showcase quality post") { hideFlags = HideFlags.DontSave };
            _object.transform.SetParent(parent, false);
            _volume = _object.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 35; // (over the look's, the switches' and the kept files' tuning (30); under the live screen's drain (50))
            _volume.weight = 1;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.DontSave;
            profile.name = "Lane 5 quality post";
            _bloom = profile.Add<Bloom>(false);
            _vignette = profile.Add<Vignette>(false);
            _grain = profile.Add<FilmGrain>(false);
            _dof = profile.Add<DepthOfField>(false);
            _dof.mode.Override(DepthOfFieldMode.Off);
            _blur = profile.Add<MotionBlur>(false);
            _blur.intensity.Override(0f);
            _chromatic = profile.Add<ChromaticAberration>(false);
            _chromatic.intensity.Override(0f);
            _lens = profile.Add<LensDistortion>(false);
            _lens.intensity.Override(0f);
            _panini = profile.Add<PaniniProjection>(false);
            _panini.distance.Override(0f);
            _volume.sharedProfile = profile;
        }

        /// <summary>Turn off the profile's switches the step cannot pay for (only off, never on: a capture's <c>-off</c> still holds).</summary>
        public static void Gate(ShowcaseProfile profile)
        {
            QualitySpec q = Spec;
            if (!q.MotionBlur || !Choice.MotionBlur || Choice.GradingOnly) profile.MotionBlur = false;
            if (Choice.GradingOnly) profile.Bloom = false;
            if (!q.Volumetric) profile.Volumetric = false;
            if (!q.Ssao) profile.Ssao = false;
        }

        /// <summary>
        /// Gate the profile's switches by the step (each only off, never on: a capture's <c>-off</c> still holds) and put the step's post over <paramref name="look"/>
        /// (the look's own Volume profile: its bloom, vignette and grain are the base the step scales).
        /// </summary>
        public void Apply(ShowcaseProfile profile, VolumeProfile look, Light sun, ScriptableRendererData rendererData) => Apply(profile, new[] { look }, sun, rendererData);

        /// <summary><see cref="Apply(ShowcaseProfile, VolumeProfile, Light, ScriptableRendererData)"/> over several profiles, the highest priority first (a kept file's tuning, then the look's).</summary>
        public void Apply(ShowcaseProfile profile, VolumeProfile[] looks, Light sun, ScriptableRendererData rendererData)
        {
            QualitySpec q = Spec;
            Gate(profile);
            if (rendererData != null && !q.Ssao) foreach (ScriptableRendererFeature f in rendererData.rendererFeatures) if (f is ScreenSpaceAmbientOcclusion) f.SetActive(false);

            float bloom = Base<Bloom>(looks, c => c.intensity), vignette = Base<Vignette>(looks, c => c.intensity), grain = Base<FilmGrain>(looks, c => c.intensity);
            if (!profile.Bloom) bloom = 0f; // (this volume is over the switches': their bloom off still holds)
            _bloom.intensity.Override(bloom * q.BloomGain);
            _bloom.highQualityFiltering.Override(q.BloomHighQuality);
            _bloom.downscale.Override(q.BloomQuarter ? BloomDownscaleMode.Quarter : BloomDownscaleMode.Half);
            _vignette.intensity.Override(Mathf.Min(vignette, q.VignetteMost));
            _grain.intensity.Override(grain * q.GrainGain);
            _grain.active = q.GrainGain > 0f && grain > 0f;
            bool gradeOnly = Choice.GradingOnly;
            if (gradeOnly) { _bloom.intensity.Override(0f); _vignette.intensity.Override(0f); _grain.active = false; }
            _dof.active = _blur.active = _chromatic.active = _lens.active = _panini.active = gradeOnly;

            if (sun != null && sun.shadows == LightShadows.Soft)
            {
                var data = sun.GetUniversalAdditionalLightData();
                if (data != null) data.softShadowQuality = q.SoftShadows <= 1 ? SoftShadowQuality.Low : q.SoftShadows == 2 ? SoftShadowQuality.Medium : SoftShadowQuality.High;
            }
            if (sun != null && q.SoftShadows == 0) sun.shadows = LightShadows.Hard;

            _urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (_urp == null) return;
            _own ??= (_urp.mainLightShadowmapResolution, _urp.renderScale, _urp.cascade2Split, _urp.cascade3Split, _urp.cascade4Split);
            _urp.msaaSampleCount = Mathf.Min(_urp.msaaSampleCount, q.Msaa);
            _urp.shadowCascadeCount = Mathf.Min(_urp.shadowCascadeCount, q.Cascades);
            _urp.mainLightShadowmapResolution = Mathf.Min(_own.Value.res, q.ShadowResolution);
            _urp.renderScale = Mathf.Min(_own.Value.scale, q.RenderScale);
            _ownFilter ??= _urp.upscalingFilter;
            // (Phone Low: no STP pass; URP scales the picture up with a plain linear filter in its final blit)
            _urp.upscalingFilter = Choice.GradingOnly ? UpscalingFilterSelection.Linear : _ownFilter.Value;
            _dynamic = Choice.DynamicResolution ? new DynamicScale(q.RenderScaleLeast, _urp.renderScale, 1000f / 60f) : null;
            _reachShown = -1f;
            SetReach(q.ShadowReach);
        }

        /// <summary>The value the highest of <paramref name="profiles"/> that sets it gives a parameter (0: none sets it).</summary>
        private static float Base<T>(VolumeProfile[] profiles, Func<T, VolumeParameter<float>> parameter) where T : VolumeComponent
        {
            foreach (VolumeProfile p in profiles)
            {
                if (p == null || !p.TryGet(out T c) || !c.active) continue;
                VolumeParameter<float> v = parameter(c);
                if (v.overrideState) return v.value;
            }
            return 0f;
        }

        /// <summary>
        /// Each frame, after the camera is placed: the shadow reach for the battle camera (<paramref name="cameraToFight"/> m from the fight's middle, the fight
        /// <paramref name="fightRadius"/> m across; moved in 5 m steps so the cascades do not swim), and dynamic resolution in a playing game.
        /// </summary>
        public void Frame(float cameraToFight, float fightRadius)
        {
            if (_urp == null || !ReferenceEquals(QualitySettings.renderPipeline, _urp)) return;
            SetReach(QualityRules.ShadowReach(Spec, cameraToFight, fightRadius));
            if (_dynamic != null && Application.isPlaying) _urp.renderScale = _dynamic.Frame(Time.unscaledDeltaTime * 1000f);
        }

        /// <summary><see cref="Frame(float, float)"/> for the battle camera and the men of <paramref name="drawn"/> still in the fight (their pelvises' middle and spread).</summary>
        public void Frame(Camera camera, FrameBuffer drawn)
        {
            if (camera == null || drawn == null || drawn.FighterCount == 0) return;
            Vector3 c = Vector3.zero; int n = 0;
            for (int i = 0; i < drawn.FighterCount; i++) if (FrameFlags.State(drawn.Flags[i]) != FrameFlags.Out) { c += drawn.Particle(i, Hacs.Sim.P.Pelvis); n++; }
            if (n == 0) return;
            c /= n;
            float r = 0f;
            for (int i = 0; i < drawn.FighterCount; i++) if (FrameFlags.State(drawn.Flags[i]) != FrameFlags.Out) r = Mathf.Max(r, (drawn.Particle(i, Hacs.Sim.P.Pelvis) - c).magnitude);
            Frame((camera.transform.position - c).magnitude, r);
        }

        private void SetReach(float reach)
        {
            reach = Mathf.Ceil(reach / 5f) * 5f;
            if (Mathf.Abs(reach - _reachShown) < 0.01f) return;
            _reachShown = reach;
            _urp.shadowDistance = reach;
            float[] s = QualityRules.Splits(_urp.shadowCascadeCount, reach);
            if (s.Length == 1) _urp.cascade2Split = s[0];
            else if (s.Length == 2) _urp.cascade3Split = new Vector2(s[0], s[1]);
            else if (s.Length == 3) _urp.cascade4Split = new Vector3(s[0], s[1], s[2]);
        }

        /// <summary>Put the URP asset's own values back (the director puts back MSAA, the reach and the cascade count itself).</summary>
        public void Restore()
        {
            if (_urp != null && _own != null)
            {
                _urp.mainLightShadowmapResolution = _own.Value.res;
                _urp.renderScale = _own.Value.scale;
                _urp.cascade2Split = _own.Value.split2;
                _urp.cascade3Split = _own.Value.split3;
                _urp.cascade4Split = _own.Value.split4;
                if (_ownFilter != null) _urp.upscalingFilter = _ownFilter.Value;
            }
            _ownFilter = null;
            _own = null;
            _urp = null;
        }

        public void Destroy()
        {
            Restore();
            if (_volume != null && _volume.sharedProfile != null) UnityEngine.Object.DestroyImmediate(_volume.sharedProfile);
            if (_object != null) UnityEngine.Object.DestroyImmediate(_object);
        }
    }
}
