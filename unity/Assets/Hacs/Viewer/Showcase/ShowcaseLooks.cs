using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// What a look of the showcase turns on: the sun, the sky, the ambient light, the fog (the numbers of <see cref="ShowcaseLook"/>) and the Volume's post
    /// effects (<see cref="Fill"/>). The project's colour space is gamma (the parity look's), so these are tuned by eye in that space.
    /// </summary>
    public static class ShowcaseLooks
    {
        public const int Count = 3;

        public static ShowcaseLook Spec(int look)
        {
            switch (look)
            {
                case 0:
                    return new ShowcaseLook
                    {
                        Name = "Late afternoon",
                        SunColour = new Color(1.00f, 0.88f, 0.72f), SunIntensity = 1.3f, SunElevation = 26f, SunAzimuth = 300f, ShadowStrength = 0.92f,
                        AmbientSky = new Color(0.50f, 0.58f, 0.76f) * 0.9f, AmbientEquator = new Color(0.58f, 0.50f, 0.42f) * 0.8f, AmbientGround = new Color(0.34f, 0.28f, 0.20f) * 0.7f,
                        FogColour = new Color(0.80f, 0.70f, 0.58f), FogDensity = 0.0085f,
                        SkyTint = new Color(0.50f, 0.50f, 0.56f), SkyGround = new Color(0.80f, 0.74f, 0.66f), Atmosphere = 1.0f, SunSize = 0.04f, Exposure = 1.1f,
                    };
                case 1:
                    return new ShowcaseLook
                    {
                        Name = "Overcast morning",
                        SunColour = new Color(0.86f, 0.91f, 1.00f), SunIntensity = 0.95f, SunElevation = 46f, SunAzimuth = 262f, ShadowStrength = 0.62f,
                        AmbientSky = new Color(0.62f, 0.68f, 0.78f) * 0.82f, AmbientEquator = new Color(0.60f, 0.62f, 0.64f) * 0.7f, AmbientGround = new Color(0.34f, 0.34f, 0.32f) * 0.62f,
                        FogColour = new Color(0.70f, 0.75f, 0.80f), FogDensity = 0.0125f,
                        SkyTint = new Color(0.62f, 0.64f, 0.68f), SkyGround = new Color(0.70f, 0.75f, 0.80f), Atmosphere = 0.62f, SunSize = 0.015f, Exposure = 1.0f,
                    };
                default:
                    return new ShowcaseLook
                    {
                        Name = "Dusk",
                        SunColour = new Color(1.00f, 0.60f, 0.38f), SunIntensity = 1.5f, SunElevation = 11f, SunAzimuth = 76f, ShadowStrength = 0.95f,
                        AmbientSky = new Color(0.34f, 0.38f, 0.66f) * 0.95f, AmbientEquator = new Color(0.55f, 0.38f, 0.40f) * 0.75f, AmbientGround = new Color(0.26f, 0.20f, 0.22f) * 0.7f,
                        FogColour = new Color(0.60f, 0.42f, 0.42f), FogDensity = 0.0072f,
                        SkyTint = new Color(0.55f, 0.46f, 0.62f), SkyGround = new Color(0.60f, 0.42f, 0.42f), Atmosphere = 1.0f, SunSize = 0.05f, Exposure = 0.9f,
                    };
            }
        }

        /// <summary>Put the post effects of a look into a Volume profile (the builder saves the three as assets).</summary>
        public static void Fill(VolumeProfile profile, int look)
        {
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            var adjust = profile.Add<ColorAdjustments>(true);
            var balance = profile.Add<WhiteBalance>(true);
            var vignette = profile.Add<Vignette>(true);
            var grain = profile.Add<FilmGrain>(true);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);

            bloom.highQualityFiltering.Override(true);
            bloom.clamp.Override(40f);
            vignette.smoothness.Override(0.55f);
            vignette.rounded.Override(false);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.response.Override(0.8f);

            switch (look)
            {
                case 0: // a warm late afternoon: the sun low and gold, the shadows cool, a little glow on the bright steel
                    bloom.threshold.Override(0.85f); bloom.intensity.Override(0.38f); bloom.scatter.Override(0.68f); bloom.tint.Override(new Color(1f, 0.9f, 0.75f));
                    adjust.postExposure.Override(0.3f); adjust.contrast.Override(8f); adjust.saturation.Override(0f); adjust.colorFilter.Override(new Color(1f, 0.97f, 0.92f));
                    balance.temperature.Override(8f); balance.tint.Override(2f);
                    vignette.intensity.Override(0.30f); vignette.color.Override(new Color(0.08f, 0.04f, 0.02f));
                    grain.intensity.Override(0.16f);
                    smh.shadows.Override(new Vector4(0.86f, 0.93f, 1.08f, 0f)); smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f)); smh.highlights.Override(new Vector4(1.08f, 1.0f, 0.88f, 0f));
                    break;
                case 1: // an overcast morning: flat, soft, cool and a touch desaturated
                    bloom.threshold.Override(0.95f); bloom.intensity.Override(0.22f); bloom.scatter.Override(0.75f);
                    adjust.postExposure.Override(0.3f); adjust.contrast.Override(6f); adjust.saturation.Override(-10f);
                    balance.temperature.Override(-9f); balance.tint.Override(-2f);
                    vignette.intensity.Override(0.22f);
                    grain.intensity.Override(0.12f);
                    smh.shadows.Override(new Vector4(0.95f, 0.98f, 1.05f, 0f)); smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f)); smh.highlights.Override(new Vector4(1f, 1f, 1f, 0f));
                    break;
                default: // dusk: a red sun on the horizon, the sky violet, the shadows deep, strong bloom round the lit edges
                    bloom.threshold.Override(0.78f); bloom.intensity.Override(0.6f); bloom.scatter.Override(0.78f); bloom.tint.Override(new Color(1f, 0.7f, 0.6f));
                    adjust.postExposure.Override(0.8f); adjust.contrast.Override(10f); adjust.saturation.Override(14f); adjust.colorFilter.Override(new Color(1f, 0.93f, 0.95f));
                    balance.temperature.Override(-3f); balance.tint.Override(12f);
                    vignette.intensity.Override(0.38f); vignette.color.Override(new Color(0.05f, 0.02f, 0.06f));
                    grain.intensity.Override(0.2f);
                    smh.shadows.Override(new Vector4(0.9f, 0.88f, 1.15f, 0f)); smh.midtones.Override(new Vector4(1f, 0.98f, 1f, 0f)); smh.highlights.Override(new Vector4(1.12f, 0.95f, 0.85f, 0f));
                    break;
            }
        }
    }

    /// <summary>The numbers of one look (see <see cref="ShowcaseLooks.Spec"/>); its Volume profile is separate (the scene holds the three).</summary>
    public sealed class ShowcaseLook
    {
        public string Name;
        public Color SunColour; public float SunIntensity, SunElevation, SunAzimuth, ShadowStrength;
        public Color AmbientSky, AmbientEquator, AmbientGround;
        public Color FogColour; public float FogDensity;
        // Skybox/Procedural
        public Color SkyTint, SkyGround; public float Atmosphere, SunSize, Exposure;
    }
}
