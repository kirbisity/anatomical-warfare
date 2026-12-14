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
        public const int Count = 7;
        /// <summary>The flagship's look (slice F1): golden hour in the open air, its sun the place's own (the one the land's near map is baked for).</summary>
        public const int GoldenHour = 4;
        /// <summary>The flagship's look in Sekigahara's wood (slice F2): a low sun through the trees in mist, after the video the page's sengoku was tuned against.</summary>
        public const int Mist = 5;

        /// <summary>The second flagship's look (slice C1): the Colosseum's sand at noon under the awning, the air full of dust (its Volume profile is made as it is put on: the scene holds the first six).</summary>
        public const int Dust = 6;

        /// <summary>
        /// The flagship's look for a place: its family's root look (L0, Places/PlaceLookApplier: the wood in mist for Sekigahara's and the Mist family's, the dust for the
        /// Colosseum's and the Dust family's, golden hour for the field's and every other place).
        /// </summary>
        public static int ForPlace(string place) => Places.PlaceLookApplier.LookFor(place);

        /// <summary>The rule <see cref="ForPlace"/> had before the place families (L0): the A/B's "before" (PlaceLookApplier.Bypass).</summary>
        public static int ForPlaceBefore(string place) => place == "sengoku" ? Mist : place == "colosseum" ? Dust : GoldenHour;

        /// <summary>The flagship's look for a fight: <see cref="ForPlace"/> of <see cref="PlaceOf"/>, the one way a place is read from a source (a live bout's header names no
        /// place for the Colosseum, as the replay's does not: only its key does), so that a live bout and its replay are given one look.</summary>
        public static int For(IFrameSource source) => ForPlace(PlaceOf(source));

        /// <summary>The place a fight is shown in: the record's own where it names one; the Colosseum's duel by its key (the record names only the places the parity
        /// look draws as the page does, and the Colosseum is the showcase's alone).</summary>
        public static string PlaceOf(IFrameSource source)
        {
            if (source == null) return "";
            string place = source.Arena?.Place;
            if (!string.IsNullOrEmpty(place)) return place;
            return source.Key != null && source.Key.Contains("colosseum") ? "colosseum" : "";
        }

        /// <summary>F4: the live loop's and the kept look's values put over a look's own (ShowcaseDirector.Retune).</summary>
        public static System.Action<int, ShowcaseLook> Tune;

        public static ShowcaseLook Spec(int look)
        {
            ShowcaseLook spec = Own(look);
            Tune?.Invoke(look, spec);
            return spec;
        }

        /// <summary>A look's own numbers, before the kept look's (<see cref="Tune"/>): what a place family's asset is made from (L0, PlaceLookBuilder).</summary>
        public static ShowcaseLook Untuned(int look) => Own(look);

        private static ShowcaseLook Own(int look)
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
                case 2:
                    return new ShowcaseLook
                    {
                        Name = "Dusk",
                        SunColour = new Color(1.00f, 0.60f, 0.38f), SunIntensity = 1.5f, SunElevation = 11f, SunAzimuth = 76f, ShadowStrength = 0.95f,
                        AmbientSky = new Color(0.34f, 0.38f, 0.66f) * 0.95f, AmbientEquator = new Color(0.55f, 0.38f, 0.40f) * 0.75f, AmbientGround = new Color(0.26f, 0.20f, 0.22f) * 0.7f,
                        FogColour = new Color(0.60f, 0.42f, 0.42f), FogDensity = 0.0072f,
                        SkyTint = new Color(0.55f, 0.46f, 0.62f), SkyGround = new Color(0.60f, 0.42f, 0.42f), Atmosphere = 1.0f, SunSize = 0.05f, Exposure = 0.9f,
                    };
                case GoldenHour:
                    // golden hour on the open field (the flagship, slice F1): the place's own low sun (7 degrees on the field), warm and strong, long soft shadows, a
                    // light warm fog on the men and their kit (the land and plants take the air's own haze, lit by this sun), the sky's light cool in the shadows
                    return new ShowcaseLook
                    {
                        Name = "Golden hour",
                        SunColour = new Color(1.00f, 0.78f, 0.52f), SunIntensity = 1.75f, SunElevation = 7f, SunAzimuth = 300f, ShadowStrength = 0.86f, SunFromAir = true,
                        AmbientSky = new Color(0.46f, 0.54f, 0.74f) * 0.85f, AmbientEquator = new Color(0.66f, 0.54f, 0.42f) * 0.78f, AmbientGround = new Color(0.30f, 0.26f, 0.17f) * 0.7f,
                        FogColour = new Color(0.86f, 0.71f, 0.55f), FogDensity = 0.0019f,
                        SkyTint = new Color(0.46f, 0.42f, 0.68f), SkyGround = new Color(0.80f, 0.68f, 0.55f), Atmosphere = 1.05f, SunSize = 0.03f, Exposure = 1.15f,
                        // (F2: the place's own haze marched through the sun's shadows: on the clear field a faint warmth toward the sun, in Sekigahara's mist the shafts.
                        // The land and plants already take the haze's light (the twins' envHaze, its shafts the page's 2D ones): the march adds the sun's in-scatter
                        // the shadows cut: lit air brighter than the haze's mean share of the sun (Shade), shadowed air darker, and dims nothing again)
                        Air = new ShowcaseAir { Extinction = 1f, Height = 30f, Forward = 0.6f, Sun = 0.6f, Sky = 0f, Dims = 0f, Reach = 90f, Steps = 40, SkyShare = 0.6f, Shade = 0.4f },
                    };
                case Mist:
                    // Sekigahara's wood in mist (F2, after the video the page's sengoku was tuned against: scratchpad ref forest-mist): the place's own low sun (15
                    // degrees) through the crowns, the mist white toward it and green-grey in the shade, the sky through the crowns the mist's pale light, the
                    // shafts the volumetric light's (the mist's own haze, 3.9 / 200 m at the ground, over its 16 m)
                    return new ShowcaseLook
                    {
                        Name = "Mist",
                        SunColour = new Color(1.00f, 0.86f, 0.66f), SunIntensity = 1.9f, SunElevation = 15f, SunAzimuth = 300f, ShadowStrength = 0.9f, SunFromAir = true,
                        AmbientSky = new Color(0.56f, 0.60f, 0.56f) * 0.85f, AmbientEquator = new Color(0.50f, 0.54f, 0.46f) * 0.8f, AmbientGround = new Color(0.24f, 0.26f, 0.18f) * 0.7f,
                        FogColour = new Color(0.70f, 0.72f, 0.64f), FogDensity = 0.011f,
                        SkyTint = new Color(0.82f, 0.82f, 0.78f), SkyGround = new Color(0.78f, 0.78f, 0.72f), Atmosphere = 0.35f, SunSize = 0.06f, Exposure = 1.45f,
                        // (F3: the sky is the mist's, white-grey: Skybox/Procedural showed a deep blue above the crowns, and lit the steel with it)
                        MistSky = true, SkyZenith = new Color(0.60f, 0.63f, 0.66f, 0.7f), SkyHorizon = new Color(0.80f, 0.80f, 0.76f), SkyGlow = new Color(1.00f, 0.90f, 0.72f) * 1.6f,
                        SkyGlowTight = 24f, SkyCloud = 0.10f, AirTone = new Color(0.46f, 0.52f, 0.48f, 1f),
                        // (F3: the sun's light in the mist is all the march's: lit air white, strongly ahead of the sun, shadowed air the shade's grey-green, AirTone: so the shafts are cut)
                        Air = new ShowcaseAir { Extinction = 1f, Height = 16f, Forward = 0.45f, Sun = 0.22f, Sky = 0f, Dims = 0f, Reach = 70f, Steps = 56, SkyShare = 0.6f, Shade = 0f },
                    };
                case Dust:
                    // the Colosseum at noon (C1, after the user's two pictures): a high white-gold sun through the awning's gaps (the page's: 54 degrees, from the west of south),
                    // the sand's own bounce the fill, the air a warm dust the shafts are cut in
                    return new ShowcaseLook
                    {
                        Name = "Dust",
                        SunColour = new Color(1.00f, 0.93f, 0.80f), SunIntensity = 8f, SunElevation = 54f, SunAzimuth = 121f, ShadowStrength = 0.95f,
                        // (L0: the sun is its air's (the Colosseum's PLACE_ENV day: 54 degrees, azimuth -2.6 rad, the 121 degrees' yaw), lifted by the kept file as the wood's is)
                        SunFromAir = true,
                        AmbientSky = new Color(0.62f, 0.60f, 0.56f) * 0.85f, AmbientEquator = new Color(0.66f, 0.56f, 0.42f) * 0.8f, AmbientGround = new Color(0.52f, 0.42f, 0.28f) * 0.7f,
                        FogColour = new Color(0.74f, 0.64f, 0.50f), FogDensity = 0.004f,
                        SkyTint = new Color(0.62f, 0.62f, 0.62f), SkyGround = new Color(0.80f, 0.72f, 0.60f), Atmosphere = 0.8f, SunSize = 0.04f, Exposure = 1.2f,
                        Air = new ShowcaseAir { Extinction = 0.02f, Height = 14f, Forward = 0.6f, Sun = 0.3f, Sky = 0.3f, Dims = 1f, Reach = 80f, Steps = 56, SkyShare = 0.6f, Shade = 0f, Even = 0.7f, Wisp = 0.6f, WispScale = 0.1f },
                    };
                default:
                    // night: a pale moon low in a deep blue sky, the ground dark, and torches (point lights with shadows) round the fight
                    return new ShowcaseLook
                    {
                        Name = "Night",
                        SunColour = new Color(0.55f, 0.65f, 1.00f), SunIntensity = 0.28f, SunElevation = 32f, SunAzimuth = 210f, ShadowStrength = 0.85f,
                        AmbientSky = new Color(0.10f, 0.14f, 0.28f), AmbientEquator = new Color(0.07f, 0.09f, 0.16f), AmbientGround = new Color(0.04f, 0.04f, 0.07f),
                        FogColour = new Color(0.05f, 0.07f, 0.13f), FogDensity = 0.012f,
                        SkyTint = new Color(0.18f, 0.24f, 0.45f), SkyGround = new Color(0.05f, 0.06f, 0.10f), Atmosphere = 0.35f, SunSize = 0.012f, Exposure = 0.34f,
                        Torches = 4,
                    };
            }
        }

        /// <summary>
        /// A look's post numbers (L0: the families' post is numbers over one stack, <see cref="Fill(VolumeProfile, ShowcasePost)"/>; a place moves them by its grade's
        /// deltas in the tune volume). The values the builder's six profiles were filled with, look for look.
        /// </summary>
        public static ShowcasePost PostOf(int look)
        {
            switch (look)
            {
                case 0: // a warm late afternoon: the sun low and gold, the shadows cool, a little glow on the bright steel
                    return new ShowcasePost { BloomThreshold = 0.85f, BloomIntensity = 0.38f, BloomScatter = 0.68f, BloomTint = new Color(1f, 0.9f, 0.75f), BloomTinted = true, Exposure = 0.3f, Contrast = 8f, Saturation = 0f, Filter = new Color(1f, 0.97f, 0.92f), Filtered = true, Temperature = 8f, Tint = 2f, Vignette = 0.30f, VignetteColour = new Color(0.08f, 0.04f, 0.02f), VignetteColoured = true, Grain = 0.16f, Shadows = new Vector4(0.86f, 0.93f, 1.08f, 0f), Midtones = new Vector4(1f, 1f, 1f, 0f), Highlights = new Vector4(1.08f, 1.0f, 0.88f, 0f) };
                case 1: // an overcast morning: flat, soft, cool and a touch desaturated
                    return new ShowcasePost { BloomThreshold = 0.95f, BloomIntensity = 0.22f, BloomScatter = 0.75f, Exposure = 0.3f, Contrast = 6f, Saturation = -10f, Temperature = -9f, Tint = -2f, Vignette = 0.22f, Grain = 0.12f, Shadows = new Vector4(0.95f, 0.98f, 1.05f, 0f), Midtones = new Vector4(1f, 1f, 1f, 0f), Highlights = new Vector4(1f, 1f, 1f, 0f) };
                case GoldenHour: // golden hour: warm highlights, the shadows a little cool, a soft bloom on the sunlit steel and the grass against the sun, a light vignette
                    return new ShowcasePost { BloomThreshold = 0.82f, BloomIntensity = 0.45f, BloomScatter = 0.72f, BloomTint = new Color(1f, 0.86f, 0.66f), BloomTinted = true, Exposure = 0.25f, Contrast = 12f, Saturation = 2f, Filter = new Color(1f, 0.98f, 0.95f), Filtered = true, Temperature = 5f, Tint = 6f, Vignette = 0.28f, VignetteColour = new Color(0.08f, 0.04f, 0.02f), VignetteColoured = true, Grain = 0.12f, Shadows = new Vector4(0.88f, 0.95f, 1.1f, 0f), Midtones = new Vector4(1f, 1f, 1f, 0f), Highlights = new Vector4(1.06f, 1.0f, 0.93f, 0f) };
                case Mist: // the wood in mist: the mist's light bloomed toward the sun, the shade's green-grey kept, a firm contrast for the black trunks, a light vignette
                    return new ShowcasePost { BloomThreshold = 0.8f, BloomIntensity = 0.6f, BloomScatter = 0.8f, BloomTint = new Color(1f, 0.9f, 0.74f), BloomTinted = true, Exposure = 0f, Contrast = 16f, Saturation = -4f, Filter = new Color(0.98f, 1f, 0.97f), Filtered = true, Temperature = 2f, Tint = 4f, Vignette = 0.3f, VignetteColour = new Color(0.04f, 0.04f, 0.03f), VignetteColoured = true, Grain = 0.12f, Shadows = new Vector4(0.94f, 1.0f, 0.98f, 0f), Midtones = new Vector4(1f, 1f, 1f, 0f), Highlights = new Vector4(1.05f, 1.0f, 0.94f, 0f) };
                case Dust: // the Colosseum's dust: warm sepia, the shade brown and deep, the lit sand and linen run to near white, a tight glow on bronze and the awning's gaps
                    return new ShowcasePost { BloomThreshold = 0.9f, BloomIntensity = 0.3f, BloomScatter = 0.7f, BloomTint = new Color(1f, 0.9f, 0.72f), BloomTinted = true, Exposure = 0f, Contrast = 18f, Saturation = -12f, Filter = new Color(1f, 0.97f, 0.9f), Filtered = true, Temperature = 10f, Tint = 3f, Vignette = 0.3f, VignetteColour = new Color(0.06f, 0.035f, 0.015f), VignetteColoured = true, Grain = 0.16f, Shadows = new Vector4(1.06f, 0.98f, 0.86f, 0f), Midtones = new Vector4(1.02f, 1f, 0.95f, 0f), Highlights = new Vector4(1.06f, 1.0f, 0.9f, 0f) };
                case 3: // night: cold and dark, the torches' light bloomed, a heavy vignette
                    return new ShowcasePost { BloomThreshold = 0.7f, BloomIntensity = 0.7f, BloomScatter = 0.82f, BloomTint = new Color(1f, 0.78f, 0.55f), BloomTinted = true, Exposure = 0.9f, Contrast = 14f, Saturation = -6f, Temperature = -12f, Tint = 4f, Vignette = 0.5f, VignetteColour = new Color(0.01f, 0.01f, 0.03f), VignetteColoured = true, Grain = 0.28f, Shadows = new Vector4(0.85f, 0.92f, 1.2f, 0f), Midtones = new Vector4(1f, 1f, 1f, 0f), Highlights = new Vector4(1.2f, 1.0f, 0.82f, 0f) };
                default: // dusk: a red sun on the horizon, the sky violet, the shadows deep, strong bloom round the lit edges
                    return new ShowcasePost { BloomThreshold = 0.78f, BloomIntensity = 0.6f, BloomScatter = 0.78f, BloomTint = new Color(1f, 0.7f, 0.6f), BloomTinted = true, Exposure = 0.8f, Contrast = 10f, Saturation = 14f, Filter = new Color(1f, 0.93f, 0.95f), Filtered = true, Temperature = -3f, Tint = 12f, Vignette = 0.38f, VignetteColour = new Color(0.05f, 0.02f, 0.06f), VignetteColoured = true, Grain = 0.2f, Shadows = new Vector4(0.9f, 0.88f, 1.15f, 0f), Midtones = new Vector4(1f, 0.98f, 1f, 0f), Highlights = new Vector4(1.12f, 0.95f, 0.85f, 0f) };
            }
        }

        /// <summary>Put the post effects of a look into a Volume profile (the builder saves the first six as assets).</summary>
        public static void Fill(VolumeProfile profile, int look) => Fill(profile, PostOf(look));

        /// <summary>The one stack every look's post is (tone mapping, bloom, colour, white balance, vignette, grain, shadows-midtones-highlights), its numbers <paramref name="post"/>'s.</summary>
        public static void Fill(VolumeProfile profile, ShowcasePost post)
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

            bloom.threshold.Override(post.BloomThreshold); bloom.intensity.Override(post.BloomIntensity); bloom.scatter.Override(post.BloomScatter);
            if (post.BloomTinted) bloom.tint.Override(post.BloomTint);
            adjust.postExposure.Override(post.Exposure); adjust.contrast.Override(post.Contrast); adjust.saturation.Override(post.Saturation);
            if (post.Filtered) adjust.colorFilter.Override(post.Filter);
            balance.temperature.Override(post.Temperature); balance.tint.Override(post.Tint);
            vignette.intensity.Override(post.Vignette);
            if (post.VignetteColoured) vignette.color.Override(post.VignetteColour);
            grain.intensity.Override(post.Grain);
            smh.shadows.Override(post.Shadows); smh.midtones.Override(post.Midtones); smh.highlights.Override(post.Highlights);
        }
    }

    /// <summary>
    /// A look's post numbers (<see cref="ShowcaseLooks.PostOf"/>): bloom, the colour adjustments, white balance, vignette, grain and the three tones. A value whose flag
    /// is false is left at the component's own (not overridden), as the look's profile had it. Serializable: a place family's asset keeps its post (L0, PlaceFamily).
    /// </summary>
    [System.Serializable]
    public struct ShowcasePost
    {
        public float BloomThreshold, BloomIntensity, BloomScatter; public Color BloomTint; public bool BloomTinted;
        public float Exposure, Contrast, Saturation; public Color Filter; public bool Filtered;
        public float Temperature, Tint;
        public float Vignette; public Color VignetteColour; public bool VignetteColoured;
        public float Grain;
        public Vector4 Shadows, Midtones, Highlights;
    }

    /// <summary>
    /// The numbers of one look (see <see cref="ShowcaseLooks.Spec"/>); its Volume profile is separate (the scene holds the three). Serializable: a place family's asset
    /// keeps its look (L0, Places/PlaceFamily).
    /// </summary>
    [System.Serializable]
    public sealed class ShowcaseLook
    {
        /// <summary>A copy (every field a value: the air is a struct).</summary>
        public ShowcaseLook Clone() => (ShowcaseLook)MemberwiseClone();

        /// <summary>(round 24) This look made a copy of <paramref name="o"/>, field for field, as <see cref="Clone"/> makes one (into a kept instance, not a new one each frame).</summary>
        public ShowcaseLook CopyFrom(ShowcaseLook o)
        {
            Name = o.Name;
            SunColour = o.SunColour; SunIntensity = o.SunIntensity; SunElevation = o.SunElevation; SunAzimuth = o.SunAzimuth; ShadowStrength = o.ShadowStrength;
            AmbientSky = o.AmbientSky; AmbientEquator = o.AmbientEquator; AmbientGround = o.AmbientGround;
            FogColour = o.FogColour; FogDensity = o.FogDensity;
            SkyTint = o.SkyTint; SkyGround = o.SkyGround; Atmosphere = o.Atmosphere; SunSize = o.SunSize; Exposure = o.Exposure;
            Torches = o.Torches; SunFromAir = o.SunFromAir; Air = o.Air; MistSky = o.MistSky; AirTone = o.AirTone;
            SkyZenith = o.SkyZenith; SkyHorizon = o.SkyHorizon; SkyGlow = o.SkyGlow; SkyGlowTight = o.SkyGlowTight; SkyCloud = o.SkyCloud;
            GoboSize = o.GoboSize; GoboLit = o.GoboLit; GoboShade = o.GoboShade; GoboSoft = o.GoboSoft; GoboSway = o.GoboSway; GoboSeed = o.GoboSeed; GoboHero = o.GoboHero;
            SunLift = o.SunLift;
            return this;
        }

        public string Name;
        public Color SunColour; public float SunIntensity, SunElevation, SunAzimuth, ShadowStrength;
        public Color AmbientSky, AmbientEquator, AmbientGround;
        public Color FogColour; public float FogDensity;
        // Skybox/Procedural
        public Color SkyTint, SkyGround; public float Atmosphere, SunSize, Exposure;
        /// <summary>How many torches (point lights with shadows) stand round the fight; 0 for none.</summary>
        public int Torches;
        /// <summary>In the open air the sun's way is the place's own (the air's: the land's near map is baked for it), not <see cref="SunElevation"/> and <see cref="SunAzimuth"/>.</summary>
        public bool SunFromAir;
        /// <summary>F2: the air the volumetric light marches (<see cref="ShowcaseVolumetric"/>); its extinction 0: none. In the open air its extinction and height are the place's haze's (the env's).</summary>
        public ShowcaseAir Air;
        /// <summary>F3: the sky is the mist's (Shaders/MistSky: white-grey, burning toward the sun), not Skybox/Procedural's: its light overhead and at the horizon, the sun's
        /// glow in it (and how tight: the cosine's exponent), and the share of soft cloud.</summary>
        public bool MistSky;
        /// <summary>F3: the open air's own light (the page's haze, pale all round) away from the sun, as a share of the page's (rgb) and how much of that is on (a):
        /// the mist dark green-grey in the wood's shade, white only toward the sun, as the video's. Alpha 0: the page's air.</summary>
        public Color AirTone;
        public Color SkyZenith, SkyHorizon, SkyGlow;
        public float SkyGlowTight, SkyCloud;
        /// <summary>F5: the canopy's gaps (<see cref="ShowcaseGobo"/>, the sun's cookie): a tile's size across the sun's way (m; 0: none), the share of the canopy open,
        /// the light left under the closed part, the gaps' edge, the pattern's seed, and how far the crowns' sway moves it (m).</summary>
        public float GoboSize, GoboLit = 0.3f, GoboShade = 0.15f, GoboSoft = 0.04f, GoboSway = 0.25f;
        public int GoboSeed = 3;
        /// <summary>F5: the floor's own opening in the canopy, over its middle: its radius across the sun's way (m; 0: none).</summary>
        public float GoboHero;
        /// <summary>F5: with <see cref="SunFromAir"/>, the sun's height above the place's own (degrees added): steeper shafts through the canopy.</summary>
        public float SunLift;
    }
}
