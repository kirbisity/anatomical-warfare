using System;
using System.Collections.Generic;
using Hacs.Viewer.Env;

namespace Hacs.Viewer.Showcase.Places
{
    // The look preset system's pure half (slice L0, PLAN-PLACES section 5): a place, the level's weather and variant, and the tier, through the open air's own
    // rules (EnvPlaces.Day, EnvAir), to a ResolvedLook: which family draws the place, what the place's own data says (its sun, its haze, its weather, its
    // grade), and how far that moves it from the family's root. No Unity types: the tests run in dotnet (unity/dotnet-places) and in the editor.
    // The Unity half is PlaceLookApplier, which turns a ResolvedLook and the family's asset into the showcase's ShowcaseLook.

    /// <summary>The two render tiers (PLAN-PLACES section 5): the laptop's (today's URP asset) and the iPhone's.</summary>
    public enum PlaceTier { Pc = 0, Phone = 1 }

    /// <summary>Where a place's light comes from: the open air (PLACE_ENV), a town kit (its own air, or its light and sun alone), the storm (stagelooks.js), or PLACE_LIGHT alone.</summary>
    public enum PlaceSource { OpenAir, Town, Storm, Light }

    /// <summary>
    /// The families (PLAN-PLACES section 3). A family is tuned once, on its root, and each place moves from it only by what its data says. L0 has the three roots'
    /// families (Dust, Mist, Field); a key whose family has no asset yet is drawn by <see cref="StandIn"/> (marked interim) until its slice lands.
    /// </summary>
    public static class PlaceFamilies
    {
        public const string Dust = "Dust", Mist = "Mist", Field = "Field", Snow = "Snow", Town = "Town", Coast = "Coast", Night = "Night";
        /// <summary>The families with an asset (made by PlaceLookBuilder from today's flagship values).</summary>
        public static readonly string[] Built = { Dust, Mist, Field, Night };
        /// <summary>ShowcaseLooks' indices of the roots' looks (a Unity test holds them to ShowcaseLooks.GoldenHour, Mist, Dust).</summary>
        public const int LookGoldenHour = 4, LookMist = 5, LookDust = 6, LookNight = 3;

        public static bool IsBuilt(string family) => Array.IndexOf(Built, family) >= 0;

        /// <summary>The root place of a built family (the flagship it was tuned on), else null.</summary>
        public static string RootOf(string family) => family == Dust ? "colosseum" : family == Mist ? "sengoku" : family == Field ? "field" : family == Night ? "port" : null;

        /// <summary>The ShowcaseLooks index of a built family's root look, else -1.</summary>
        public static int RootLookOf(string family) => family == Dust ? LookDust : family == Mist ? LookMist : family == Field ? LookGoldenHour : family == Night ? LookNight : -1;

        /// <summary>
        /// The family that draws <paramref name="key"/> under its data <paramref name="data"/>, its table's being <paramref name="family"/>: the Dust family is the dust's air,
        /// its root's sepia grade (white balance +10, a warm filter and tones), the Colosseum's sky and its warm ambient; a place of it in the open air under another
        /// weather (a clear day the page brings) is drawn by the Field, the open air's clear-day family, which its data then moves. 12-20: Tumu (the Gobi steppe under the
        /// card's clear sky, PLACE_ENV.mobei's grey-brown gravel) drew an orange desert under a cream sky where the page's same view is grey-brown under a pale one.
        /// The root itself, and every place under a dust (Mobei, Ain Jalut, Carrhae, Hattin), keep the family.
        /// </summary>
        public static string DrawnBy(string family, string key, PlaceData data) =>
            family == Dust && key != RootOf(Dust) && data != null && data.Open && (data.WeatherName != DustWeather || DustSteppeByField) ? Field : family;

        /// <summary>
        /// (next19) Whether a place under the open air's dust (the Gobi, Carrhae, Ain Jalut, Hattin) is drawn by the Field too, the steppe's finish (PlaceWeatherLook.Steppe)
        /// over it, in place of the Colosseum's arena grade: as round 4 found for the plain and 12-20 for Tumu, the sepia drew the page's pale grey-beige steppe (next19's
        /// web stills of both) an orange desert under brown mountains, against the owner's steppe references. Off, they keep the Dust family as before.
        /// </summary>
        public static bool DustSteppeByField = true;

        /// <summary>The open air's dust weather (ENV.weathers.dust), the air the Dust family was tuned under.</summary>
        public const string DustWeather = "dust";

        /// <summary>The family that draws a place of <paramref name="family"/> now: itself if built, else Field (golden hour: every place but the two flagships' had it before L0).</summary>
        public static string StandIn(string family) => IsBuilt(family) ? family : Field;
    }

    /// <summary>
    /// What a place's own tuning adds to its family's look beyond its data (PlaceLookOverride, a family slice's work): all zero is no change. In L0 every place's
    /// is zero; a root's must stay zero (the root reproduces itself), which a test holds.
    /// </summary>
    [Serializable]
    public struct PlaceOverrideData
    {
        /// <summary>Degrees added to the sun's elevation and to its turn about the vertical.</summary>
        public float SunLift, SunTurn;
        /// <summary>Stops added to the sun's intensity, to the men's fog density and to the post's exposure.</summary>
        public float SunStops, FogStops, ExposureStops;
        /// <summary>The place keeps its family's look whatever its data says (the deltas are not applied).</summary>
        public bool IgnoreData;

        public bool IsIdentity => SunLift == 0 && SunTurn == 0 && SunStops == 0 && FogStops == 0 && ExposureStops == 0 && !IgnoreData;
    }

    /// <summary>
    /// The caps a tier puts on a place (PLAN-PLACES section 5: the iPhone tier's 2048 shadows, 2 cascades, no MSAA, no SSAO, a half-resolution 24-step march, grass at 25%).
    /// A zero is "as the PC tier has it" (the asset's or the look's own), so the PC tier changes nothing.
    /// </summary>
    [Serializable]
    public struct PlaceCaps
    {
        public float GrassShare;
        public int MarchSteps;
        public bool MarchHalf;
        public int Cascades, ShadowResolution, Msaa, TerrainResolution;
        public bool NoSsao;
        public float RenderScale;
        /// <summary>The indirect blades (PlaceBlades, terrain design S1): their reach (m) and their density's share of the PC's (0: the PC's, 40 m and all).</summary>
        public float BladeReach, BladeDensity;
        /// <summary>
        /// The local light probes off: the global SH ambient alone (ShowcaseDirector's one probe) in place of the baked adaptive probe volumes. The owner (12-21): APV on
        /// every tier, the iPhone's included, and tuned back here if the phone's frame time asks it; false (APV) is the default, so an asset saved before this has it on.
        /// </summary>
        public bool NoProbes;

        public static PlaceCaps For(PlaceTier tier) => tier == PlaceTier.Phone
            ? new PlaceCaps { GrassShare = 0.25f, MarchSteps = 24, MarchHalf = true, Cascades = 2, ShadowResolution = 4096, Msaa = 1, TerrainResolution = 513, NoSsao = false, RenderScale = 0.8f, BladeReach = 25f, BladeDensity = 0.25f, NoProbes = false }
            : new PlaceCaps { GrassShare = 1f, MarchSteps = 0, MarchHalf = false, Cascades = 0, ShadowResolution = 0, Msaa = 0, TerrainResolution = 1025, NoSsao = false, RenderScale = 1f, BladeReach = 0f, BladeDensity = 0f, NoProbes = false };

        /// <summary>Whether a place is lit by its adaptive probe volumes: they are baked for its scene and the tier's caps do not turn them off (else the global SH).</summary>
        public static bool ProbesOn(PlaceCaps caps, bool baked) => baked && !caps.NoProbes;
    }

    /// <summary>One key's row of the place table: the family planned for it, the family that draws it now, its override.</summary>
    public sealed class PlaceTableRow
    {
        public string Key, Planned, Family;
        public PlaceOverrideData Override;
    }

    /// <summary>
    /// The place table as plain data (PlaceLookTable.asset's, or <see cref="Default"/>): the 29 keys to a family and an override. A key the table lacks (a custom
    /// place, a record that names none) is drawn by Field with no override, as every place but the flagships' was before L0.
    /// </summary>
    public sealed class PlaceTableData
    {
        public readonly Dictionary<string, PlaceTableRow> Rows = new Dictionary<string, PlaceTableRow>();

        public PlaceTableRow Row(string key)
        {
            if (key != null && Rows.TryGetValue(key, out PlaceTableRow row)) return row;
            return new PlaceTableRow { Key = key ?? "", Planned = "", Family = PlaceFamilies.Field };
        }

        public void Add(string key, string planned, string family = null, PlaceOverrideData over = default) =>
            Rows[key] = new PlaceTableRow { Key = key, Planned = planned, Family = family ?? PlaceFamilies.StandIn(planned), Override = over };

        /// <summary>PLAN-PLACES section 3's families for the 29 keys; each drawn by its family if built, else by Field.</summary>
        public static PlaceTableData Default()
        {
            var t = new PlaceTableData();
            foreach (string k in new[] { "colosseum", "carrhae", "mobei" }) t.Add(k, PlaceFamilies.Dust);
            // (round 4: the plain was planned Dust, and the Colosseum's sepia grade drew its olive grass and brown soil a strong yellow; its own air is a clear field's
            // (34 km visibility, olive grass, a 38-degree sun), not a dust's (Carrhae's 4.2 km), so the Field draws it)
            foreach (string k in new[] { "sengoku", "lastgate" }) t.Add(k, PlaceFamilies.Mist);
            foreach (string k in new[] { "field", "meadow", "catalaunian", "cerignola", "agincourt", "sarhu", "pearlRiver", "plain" }) t.Add(k, PlaceFamilies.Field);
            // (round 5: the Night family is built, rooted on the port at 2:15 a.m. (the Night look); its places are the electric ones. The ring (a daylight duel
            // under its lifted sun), the training yard and Dunnottar (a dusk headland) were planned Night but are daylight places: the Field draws them, as before)
            foreach (string k in new[] { "ring", "stage", "dunnottar" }) t.Add(k, PlaceFamilies.Field);
            foreach (string k in new[] { "pyongyang", "pyongyangtown", "edoMansion" }) t.Add(k, PlaceFamilies.Snow);
            foreach (string k in new[] { "town", "canaltown", "cajamarca" }) t.Add(k, PlaceFamilies.Town);
            foreach (string k in new[] { "coastFort", "coastVillage", "hospitallerFort" }) t.Add(k, PlaceFamilies.Coast);
            foreach (string k in new[] { "port", "subway", "stadium" }) t.Add(k, PlaceFamilies.Night);
            return t;
        }
    }

    /// <summary>
    /// A place's own data under a weather, as the page would light it: the sun's way (azimuth rad from +x toward +z, elevation degrees: the open air's measure),
    /// the haze (visibility and height, m), the weather and its grade, and (in the open air) the sun's light on the ground. Every place has a light
    /// (<see cref="Light"/>) and a floor (<see cref="Arena"/>).
    /// </summary>
    public sealed class PlaceData
    {
        public string Key;
        public PlaceSource Source;
        /// <summary>The open air draws it (a PLACE_ENV place or a town that described itself), and <see cref="Day"/>, <see cref="Weather"/>, <see cref="SunColour"/> are set.</summary>
        public bool Open;
        public EnvPlace Day;
        public EnvWeather Weather;
        public string WeatherName, Variant;
        public bool HasSun;
        public double SunAzimuth, SunElevation;
        public double Visibility, HazeHeight;
        /// <summary>The sun's light on the ground (display, EnvAir.State), null outside the open air.</summary>
        public double[] SunColour;
        /// <summary>
        /// The page's exposure for the place (post.js envMeter, EnvToneMath.Meter) as stops, the weather's own grade stops taken out (they are <see cref="Ev"/>), the mean of the
        /// eight level ways a camera can look: what the page's meter does to the sun's light on the ground before it is shown. 0 outside the open air.
        /// </summary>
        public double MeterStops;
        /// <summary>
        /// The haze's part of <see cref="MeterStops"/> (stops, 0 or less): the page's meter with the haze in the view less the meter without it. A thick, bright mist
        /// fills the frame with its own light and the page's camera stops down for it (Nanjing's dawn mist, -0.58); the director's incident key (the light on level
        /// ground) does not see it. 0 outside the open air.
        /// </summary>
        public double HazeStops;
        /// <summary>The open air's haze at the ground for green light (per m: EnvAir.State's extinction times its hue's green, the env's uEnvHaze.y); 0 outside the open air.</summary>
        public double HazeExtinction;
        public double Ev, Contrast, Saturation, White, Warmth, Split, Bloom;
        public double Cover, Wet, Snow;
        /// <summary>How closed the sky is (EnvAir.LidOf: the cloud cover's lid, or a wet and gloomy weather's), 0 to 1; 0 outside the open air.</summary>
        public double Lid;
        public string FallKind;
        public double? FallShare;
        public bool Night;
        public PlaceLightEntry Light;
        public PlaceArenaEntry Arena;
        public EnvWind Wind;
    }

    /// <summary>
    /// How far a place's data moves it from its family's root (each the place's over the root's, or the place's less the root's): identity for the root itself,
    /// and wherever either has no open air (a hall's PLACE_LIGHT is another measure than the open air's: such a place keeps its family's look until its own slice).
    /// </summary>
    public struct PlaceDeltas
    {
        /// <summary>Degrees: the place's sun elevation less the root's, and its turn (azimuth) less the root's.</summary>
        public double SunElevation, SunTurn;
        /// <summary>
        /// The sun's light on the ground as the page shows it (<see cref="PlaceData.SunColour"/> after its meter, <see cref="PlaceData.MeterStops"/>): the place's over the root's,
        /// its brightest channel's ratio (<see cref="SunGain"/>) and the colour of the ratio (<see cref="SunTint"/>, its brightest channel 1).
        /// </summary>
        public double SunGain;
        public double[] SunTint;
        /// <summary>The root's visibility over the place's (the men's fog density times this) and the place's haze height over the root's.</summary>
        public double FogGain, HazeHeightGain;
        /// <summary>The weathers' grades: stops added, contrast and saturation and bloom as ratios, warmth added.</summary>
        public double Ev, ContrastGain, SaturationGain, Warmth, BloomGain;

        public static PlaceDeltas Identity => new PlaceDeltas { SunGain = 1, SunTint = new double[] { 1, 1, 1 }, FogGain = 1, HazeHeightGain = 1, ContrastGain = 1, SaturationGain = 1, BloomGain = 1 };

        public bool IsIdentity => SunElevation == 0 && SunTurn == 0 && SunGain == 1 && SunTint[0] == 1 && SunTint[1] == 1 && SunTint[2] == 1 && FogGain == 1 && HazeHeightGain == 1
                                  && Ev == 0 && ContrastGain == 1 && SaturationGain == 1 && Warmth == 0 && BloomGain == 1;
    }

    /// <summary>A place resolved: the family that draws it, its own data, its root's, the deltas between them, its override and its tier's caps.</summary>
    public sealed class ResolvedLook
    {
        public string Key, Level;
        public PlaceTier Tier;
        /// <summary>The family planned for the key (PLAN-PLACES section 3), the family that draws it now, and whether that is a stand-in.</summary>
        public string Planned, Family;
        public bool Interim;
        /// <summary>The family's root place and its ShowcaseLooks index.</summary>
        public string Root;
        public int RootLook;
        /// <summary>The place is its family's root under the root's own weather: the family's look as it is, nothing moved.</summary>
        public bool IsRoot;
        public PlaceData Data, RootData;
        /// <summary>(final, the shared hours) What an asked hour does to the frame against the place's tuned day (PlaceHours.LightFor); none where no hour was asked.</summary>
        public PlaceHours.HourLight Hour = PlaceHours.HourLight.None;
        public PlaceDeltas Deltas;
        /// <summary>Whether the data moved the look (not the root; both in the open air; not held by the override).</summary>
        public bool DeltasFromData;
        public PlaceOverrideData Override;
        public PlaceCaps Caps;
        /// <summary>The preset of the one weather the place is drawn under (a custom battle's pick, a mode's town weather), or null: its own weather or the level's.</summary>
        public WeatherPreset Preset;
        /// <summary>
        /// The weather is the page's, brought to the place: a battle card's (ResolveLevel) or a custom battle's pick (ResolvePreset), not the place's own day that its family's
        /// look was tuned under. What the open air does not draw itself (the men, a staged place's houses) is hazed there as the page hazes it (<see cref="PlaceLookResolver.WebFog"/>).
        /// </summary>
        public bool Brought;
        /// <summary>
        /// (next17) The place stands under a weather of its own that is not its family root's (the meadow's heavy cloud over the field's clear day): its family's look was
        /// tuned under another sky. Under its own weather the meadow drew the field's clear blue golden-hour sky and its blue fill, graded by the heavy weather's
        /// saturation and coolness: grass teal from every height, where the page's meadow is a dark green under a grey deck.
        /// </summary>
        public bool OwnWeather;
        /// <summary>(next17) The page's sky and light are drawn here (the open air's dome, the page's fill and sun, its grade alone): a weather brought, or the place's own unlike its root's.</summary>
        public bool PageSky => Brought || OwnWeather;
    }

    public static class PlaceLookResolver
    {
        private const double Deg = Math.PI / 180;

        /// <summary>A key alone, under its own weather (or <paramref name="weather"/>, a level's).</summary>
        public static ResolvedLook Resolve(string key, PlaceTier tier = PlaceTier.Pc, LevelWeather weather = null, PlaceTableData table = null, string level = null, WeatherPreset preset = null)
        {
            table ??= PlaceTableData.Default();
            key = global::Hacs.Prefs.PlaceAlias.Of(key);   // (a card's scene, by the name the place goes by now)
            PlaceTableRow row = table.Row(key);
            PlaceData data = DataOf(key ?? "", weather, preset);
            string family = PlaceFamilies.DrawnBy(row.Family, key, data);
            string root = PlaceFamilies.RootOf(family);
            PlaceData rootData = root != null ? DataOf(root, null) : data;
            // (the root is itself only under its own weather: Sekigahara's level mist is the wood under another air, so its data moves it)
            bool isRoot = key == root && weather == null && preset == null;
            bool fromData = !isRoot && data.Open && rootData.Open && !row.Override.IgnoreData;
            return new ResolvedLook
            {
                Key = key ?? "",
                Level = level,
                Tier = tier,
                Planned = row.Planned,
                Family = family,
                Interim = row.Planned != family && row.Planned != "",
                Root = root,
                RootLook = PlaceFamilies.RootLookOf(family),
                IsRoot = isRoot,
                Data = data,
                RootData = rootData,
                Deltas = fromData ? DeltasOf(rootData, data) : PlaceDeltas.Identity,
                DeltasFromData = fromData,
                Override = row.Override,
                Caps = PlaceCaps.For(tier),
                Preset = preset,
                OwnWeather = fromData && weather == null && preset == null && !data.Night && data.Source == PlaceSource.OpenAir && data.WeatherName != null && rootData.WeatherName != null && data.WeatherName != rootData.WeatherName,
            };
        }

        /// <summary>A level of SCENARIOS: its place under its weather. Null for a key that is not a level.</summary>
        public static ResolvedLook ResolveLevel(string level, PlaceTier tier = PlaceTier.Pc, PlaceTableData table = null)
        {
            LevelEntry e = PlaceLevels.Level(level);
            if (e == null) return null;
            ResolvedLook r = Resolve(e.Scene, tier, e.Weather, table, level);
            r.Brought = e.Weather != null;
            return r;
        }

        /// <summary>A mode's place (the Last Gate, Dunnottar, the Last Night) under its weather: a town kit's weather is its preset (the Last Night's, PY_NIGHT). Null for an unknown mode.</summary>
        public static ResolvedLook ResolveMode(string mode, PlaceTier tier = PlaceTier.Pc, PlaceTableData table = null)
        {
            ModeEntry e = PlaceLevels.Mode(mode);
            if (e == null) return null;
            WeatherPreset preset = e.TownWeather != null ? WeatherPresets.For(e.Place, e.TownWeather.Name) : null;
            return Resolve(e.Place, tier, e.Weather, table, mode, preset);
        }

        /// <summary>A place under a preset of the one weather (a custom battle's pick, WeatherPresets.For); null: under its own weather.</summary>
        public static ResolvedLook ResolvePreset(string key, WeatherPreset preset, PlaceTier tier = PlaceTier.Pc, PlaceTableData table = null)
        {
            ResolvedLook r = Resolve(key, tier, null, table, null, preset);
            r.Brought = preset != null;
            return r;
        }

        /// <summary>The open air's place for a key (PLACE_ENV, or a town kit's once it has described itself), or null.</summary>
        public static EnvPlace OpenPlace(string key) => PlaceHours.AirOf(key) ?? PlaceLevels.TownPlace(key);

        /// <summary>
        /// The weather the open air puts on a place under a level's (env/index.js envWeatherOf, :54-78): a weather the level names (`env`); none for the older looks'
        /// night (`dim`, `colour`, `halos`: the open air stands aside); the level's fog as the open air's mist at the same thickness; else the place's own.
        /// <paramref name="variant"/> is the level's, where the place has it.
        /// </summary>
        public static EnvWeather WeatherOf(EnvPlace own, LevelWeather level, out string variant)
        {
            variant = level?.Variant != null && own.Variants != null && own.Variants.ContainsKey(level.Variant) ? level.Variant : null;
            if (level != null)
            {
                if (level.Env != null)
                {
                    EnvWeather named = EnvLookup.Weather(level.Env) ?? PlaceLevels.TownWeather(level.Env) ?? WeatherPresets.Weather(level.Env);
                    if (named != null) return named;
                }
                if (level.Dim.HasValue || level.Colour.HasValue || level.Halos) return null;
                if (level.Fog != null) return EnvPlaces.Mist(level.Fog[0], level.Fog[1], level.Sun);
            }
            return own.OwnWeather;
        }

        /// <summary>A key's own data under a level's weather (null: its own), or under a preset of the one weather (<paramref name="preset"/>: its weather and its day over the level's).</summary>
        /// <summary>(final) The places whose air is seen this many times further than the page's (under a card's own mist), and a knob over them for a built player.</summary>
        public static readonly System.Collections.Generic.Dictionary<string, double> MistReach = new System.Collections.Generic.Dictionary<string, double> { ["canaltown"] = 2.4 };
        public static double MistKnob = 1;

        public static PlaceData DataOf(string key, LevelWeather level, WeatherPreset preset = null)
        {
            PlaceData d = DataUnder(key, level, preset != null && !preset.Overlay ? preset : null);
            if (preset != null && preset.Overlay) Overlay(d, preset);
            // (final, the canal town: the air seen further where the place says so (MistReach), a card's own mist: the page's
            // wokou mist, half gone at 40 m, hid the far bank and the town. The place's own days keep the page's numbers; their haze is thinned where it is drawn
            // (PlaceDress.HazeGain, PlaceWeatherLook.Aerial and OwnFogShare))
            if (level?.Fog != null && preset == null && d != null && key != null && MistReach.TryGetValue(key, out double reach)) d.Visibility *= reach * MistKnob;
            return d;
        }

        // (a preset laid over the place's data without the open air: its weather, its key light, its haze, its grade, what lies and falls: the Last Night's PY_NIGHT)
        private static void Overlay(PlaceData d, WeatherPreset p)
        {
            EnvWeather w = p.Weather;
            d.WeatherName = w.Name;
            d.Weather = w;
            d.HasSun = true;
            d.SunAzimuth = p.SunAzimuth;
            d.SunElevation = p.SunElevation;
            d.Visibility = w.Visibility ?? d.Visibility;
            d.HazeHeight = w.HazeHeight ?? d.HazeHeight;
            d.Night = p.Night;
            Grade(d, w);
            d.Cover = w.Cover ?? d.Cover;
            d.Lid = EnvAir.LidOf(d.Cover, w);
            d.Wet = w.Wet;
            d.Snow = w.Snow;
            d.FallKind = w.FallKind;
            d.FallShare = w.FallShare;
        }

        private static PlaceData DataUnder(string key, LevelWeather level, WeatherPreset preset)
        {
            var d = new PlaceData
            {
                Key = key,
                Light = PlaceLevels.Light(key) ?? PlaceLevels.Light("ring"),
                Arena = PlaceLevels.Arena(key),
                Wind = EnvPlaces.WindOf(key),
                Ev = EnvConfig.Tone.Grade.Ev, Contrast = EnvConfig.Tone.Grade.Contrast, Saturation = EnvConfig.Tone.Grade.Saturation,
                White = EnvConfig.Tone.Grade.White, Warmth = EnvConfig.Tone.Grade.Warmth, Split = EnvConfig.Tone.Grade.Split, Bloom = 1,
            };
            // (a preset's weather is the one system's parameters for the place; its open air the preset's where the source builds it inside the place's kit)
            EnvPlace own = preset?.Air ?? OpenPlace(key);
            EnvWeather weather = own == null ? null : preset?.Weather ?? WeatherOf(own, level, out string variant);
            if (own != null && weather != null)
            {
                // the open air (air.js envAirState): the day under the weather, its key light (the moon by night), the weather's haze over the place's air
                EnvPlace day = EnvPlaces.Day(own, weather, own.Variants != null && level?.Variant != null && own.Variants.ContainsKey(level.Variant) ? level.Variant : null);
                double[] keyLight = EnvAir.KeyOf(day);
                d.Source = PlaceHours.AirOf(key) != null ? PlaceSource.OpenAir : PlaceSource.Town;
                d.Open = true;
                d.Day = day;
                d.Weather = weather;
                d.WeatherName = weather.Name;
                d.Variant = own.Variants != null && level?.Variant != null && own.Variants.ContainsKey(level.Variant) ? level.Variant : null;
                d.HasSun = true;
                d.SunAzimuth = keyLight[0];
                d.SunElevation = keyLight[1];
                d.Visibility = weather.Visibility ?? day.AirVisibility;
                d.HazeHeight = weather.HazeHeight ?? day.AirHazeHeight;
                EnvAirState state = EnvAir.State(day, weather);
                d.SunColour = state.SunColour;
                // (1-2, the canal town's storm: a town tells the meter of its dark wet flags under half a sky, and the meter answered by opening the lens a stop over every other
                // place's storm: a rainy noon. A storm is as dark in a street as on a meadow: under one the meter reads the open land. Every other weather as the place tells it)
                EnvPlace metered = weather.Gloom >= StormGloom ? day.OpenToTheMeter() : day;
                d.MeterStops = MeterStopsOf(state, weather, metered);
                d.HazeStops = d.MeterStops - MeterStopsOf(state, weather, metered, false);
                d.HazeExtinction = state.Extinction * state.HazeHue[1];
                d.Night = day.Night != null;
                Grade(d, weather);
                d.Cover = weather.Cover ?? day.CloudCover;
                d.Lid = state.Lid;
                d.Wet = weather.Wet;
                d.Snow = weather.Snow;
                d.FallKind = weather.FallKind;
                d.FallShare = weather.FallShare;
                return d;
            }
            // the places the open air does not draw: their PLACE_LIGHT fog as the open air's mist at the same thickness (EnvPlaces.Mist's rule), and a sun where one is known
            PlaceLightEntry light = d.Light;
            double[] fog = level?.Fog ?? new[] { light.FogNear, light.FogFar };
            EnvWeather mist = EnvPlaces.Mist(fog[0], fog[1]);
            d.Visibility = mist.Visibility.Value;
            d.HazeHeight = mist.HazeHeight.Value;
            if (WeatherPresets.Storm(key, null) is WeatherPreset storm)
            {
                // (the storm's look a run starts in, a preset of the one weather: WeatherPresets.Storm)
                d.Source = PlaceSource.Storm;
                d.HasSun = true;
                d.SunAzimuth = storm.SunAzimuth;
                d.SunElevation = storm.SunElevation;
                d.Visibility = storm.Weather.Visibility.Value;
                d.Wet = storm.Weather.Wet;
            }
            else
            {
                // (a hall, the quay by night, the test yard: PLACE_LIGHT's rig, whose sun, where the place has one, stands at render.js's (6, 11, 4))
                d.Source = PlaceSource.Light;
                d.HasSun = (light.Sun ?? 0) > 0;
                double[] at = PlaceRig.SunPosition;
                d.SunAzimuth = Math.Atan2(at[2], at[0]);
                d.SunElevation = Math.Atan2(at[1], Math.Sqrt(at[0] * at[0] + at[2] * at[2])) / Deg;
            }
            return d;
        }

        /// <summary>The gloom from which a weather is a storm to the meter (the rainstorm's 0.9; the meadow's breaking cloud, 0.85, is not).</summary>
        public const double StormGloom = 0.88;

        /// <summary>The page's meter (EnvToneMath.Meter) for the place, its grade's stops taken out, averaged (as stops) over the eight level ways a camera looks.</summary>
        public static double MeterStopsOf(EnvAirState state, EnvWeather weather, EnvPlace day, bool haze = true)
        {
            EnvTone tone = EnvToneMath.Of(state, weather, day);
            if (!haze) tone.Hazed = 0;
            double sum = 0;
            for (int i = 0; i < 8; i++)
            {
                double way = i * Math.PI / 4;
                sum += Math.Log(EnvToneMath.Meter(tone, state, Math.Cos(way), Math.Sin(way)) / tone.Stops, 2);
            }
            return sum / 8;
        }

        // post.js envToneOf's grade: ENV.tone.grade with the weather's over it
        private static void Grade(PlaceData d, EnvWeather weather)
        {
            EnvGrade g = weather.Grade ?? new EnvGrade();
            d.Ev = g.Ev ?? EnvConfig.Tone.Grade.Ev;
            d.Contrast = g.Contrast ?? EnvConfig.Tone.Grade.Contrast;
            d.Saturation = g.Saturation ?? EnvConfig.Tone.Grade.Saturation;
            d.White = g.White ?? EnvConfig.Tone.Grade.White;
            d.Warmth = g.Warmth ?? EnvConfig.Tone.Grade.Warmth;
            d.Split = g.Split ?? EnvConfig.Tone.Grade.Split;
            d.Bloom = g.Bloom ?? 1;
        }

        /// <summary>How far <paramref name="place"/>'s data moves it from <paramref name="root"/>'s (both in the open air).</summary>
        public static PlaceDeltas DeltasOf(PlaceData root, PlaceData place)
        {
            var d = PlaceDeltas.Identity;
            d.SunElevation = place.SunElevation - root.SunElevation;
            d.SunTurn = Turn(place.SunAzimuth - root.SunAzimuth);
            var ratio = new double[3];
            double most = 0;
            for (int c = 0; c < 3; c++)
            {
                double shown = place.SunColour[c] * Math.Pow(2, place.MeterStops), rootShown = root.SunColour[c] * Math.Pow(2, root.MeterStops);
                ratio[c] = rootShown > 1e-9 ? shown / rootShown : 1;
                most = Math.Max(most, ratio[c]);
            }
            d.SunGain = most;
            d.SunTint = most > 1e-9 ? new[] { ratio[0] / most, ratio[1] / most, ratio[2] / most } : new double[] { 1, 1, 1 };
            d.FogGain = root.Visibility / place.Visibility;
            d.HazeHeightGain = place.HazeHeight / root.HazeHeight;
            d.Ev = place.Ev - root.Ev;
            d.ContrastGain = place.Contrast / root.Contrast;
            d.SaturationGain = place.Saturation / root.Saturation;
            d.Warmth = place.Warmth - root.Warmth;
            d.BloomGain = place.Bloom / root.Bloom;
            return d;
        }

        /// <summary>An azimuth difference (rad) as degrees in (-180, 180].</summary>
        public static double Turn(double radians)
        {
            double degrees = radians / Deg;
            degrees %= 360;
            if (degrees > 180) degrees -= 360;
            if (degrees <= -180) degrees += 360;
            return degrees;
        }

        /// <summary>
        /// The showcase sun's yaw (Unity's Euler y, degrees in [0, 360)) for an azimuth in the open air's measure: Quaternion.Euler(elevation, yaw, 0) then shines
        /// from the way (cos a cos e, sin e, -sin a cos e) in Unity's axes (the JS's z mirrored), as EnvRig turns the sun (yaw = azimuth - 90 degrees).
        /// </summary>
        public static double YawOf(double azimuth)
        {
            double yaw = (azimuth / Deg - 90) % 360;
            return yaw < 0 ? yaw + 360 : yaw;
        }

        /// <summary>
        /// The sun as a family draws a place that is not its root: the root's sun as its look draws it (the open air's own way with the look's lift, or the look's
        /// fixed elevation and yaw), moved by the place's data (its elevation and azimuth less the root's). <paramref name="rootFromAir"/>: the look takes the open
        /// air's sun (ShowcaseLook.SunFromAir) and lifts it by <paramref name="rootLift"/> degrees (clamped 2 to 85, as the director does); else the look's
        /// <paramref name="lookElevation"/> and <paramref name="lookYaw"/>. The result is clamped to 2..85 degrees.
        /// </summary>
        public static void SunFor(bool rootFromAir, double rootLift, double lookElevation, double lookYaw, PlaceData root, PlaceData place, out double elevation, out double yaw)
        {
            double drawnElevation = rootFromAir ? (rootLift != 0 ? Math.Min(85, Math.Max(2, root.SunElevation + rootLift)) : root.SunElevation) : lookElevation;
            double drawnYaw = rootFromAir ? YawOf(root.SunAzimuth) : lookYaw;
            double lift = drawnElevation - root.SunElevation;
            double turn = drawnYaw - YawOf(root.SunAzimuth);
            elevation = Math.Min(85, Math.Max(2, place.SunElevation + lift));
            yaw = (YawOf(place.SunAzimuth) + turn) % 360;
            if (yaw < 0) yaw += 360;
        }

        /// <summary>The density of Unity's exponential-squared fog that leaves 2% of the light at <paramref name="visibility"/> metres (Koschmieder: exp(-(d v)^2) = 0.02).</summary>
        public static double AirFog(double visibility) => Math.Sqrt(Hacs.Viewer.Env.EnvConfig.Air.Koschmieder) / visibility;

        /// <summary>
        /// The men's fog (Unity's exponential-squared density) at a place from its root's look's <paramref name="rootFog"/>: moved by the haze's ratio
        /// (<see cref="PlaceDeltas.FogGain"/> to the family's <paramref name="follow"/>) as before, but never thicker than the thicker of the root's own fog and the place's
        /// own air (<see cref="AirFog"/>). A look whose fog is many times its clear air's (the field's: 17 times its 18 km) does not carry that many times into a thick
        /// one (the canal town's mist of 380 m, where it hid all past 30 m); a look whose fog is under its air's (the wood's) moves by the ratio alone.
        /// </summary>
        public static double FogFor(double rootFog, double fogGain, double follow, double placeVisibility, bool brought = false)
        {
            double moved = rootFog * Math.Pow(fogGain, follow);
            double fog = Math.Min(moved, Math.Max(rootFog, AirFog(placeVisibility)));
            // (12-20: under a weather the page brought (a battle card's mist) no thinner than the page's own: at the 2% of the visibility the men stood crisp out of
            // a mist that had half hidden the ground behind them, and a staged place (the canal town, whose houses the page hazes as its land) showed no mist at all)
            return brought ? Math.Max(fog, WebFog(placeVisibility)) : fog;
        }

        /// <summary>
        /// Whether what the open air does not draw (the men, a staged place's houses) is hazed at the page's density (<see cref="WebFog"/>): under a weather the page brought
        /// (<see cref="ResolvedLook.Brought"/>) in the open air, whose haze is thicker than the family's root's (as <see cref="MarchShare"/>: a mist thinner than the wood's
        /// own keeps the wood's look as tuned). A place under its own day, and the roots, as they were.
        /// </summary>
        public static bool HazedAsThePage(ResolvedLook r) => r != null && r.Brought && r.Data != null && r.Data.Open && r.DeltasFromData && r.Deltas.FogGain > 1;

        /// <summary>
        /// The page's density for what its open air does not draw (env/index.js :402 and :928, the renderer's FogExp2 over the men and props): Unity's exponential-squared
        /// fog that agrees with the haze (Koschmieder over <paramref name="visibility"/>, per m) at ENV.air.fogMatch, 40 m, about the far side of a floor: sqrt(extinction / 40).
        /// A 226 m mist (Wokou's): 0.0208, 2% left at 95 m, where AirFog leaves it at 226.
        /// </summary>
        /// <summary>
        /// (12-21, next16) Unity's exponential fog density (per m) that draws the page's open-air haze for an eye <paramref name="eyeY"/> m up: the extinction at which a
        /// plain exponential agrees with the exponential-squared <paramref name="squared"/> at ENV.air.fogMatch (40 m: squared^2 x 40, the page's own relation, WebFog),
        /// times the haze's mean over a sight line from the eye's height above <see cref="FogEyeFrom"/> down to the ground (air.js envHazeThrough's column,
        /// <paramref name="hazeHeight"/> m its scale; none known: 1). A battle camera at a man's height sees the fog as tuned; a high one looks down through thinner air.
        /// </summary>
        public static double ExpFog(double squared, double eyeY, double hazeHeight)
        {
            double extinction = squared * squared * Hacs.Viewer.Env.EnvConfig.Air.FogMatch;
            double h = Math.Max(0, eyeY - FogEyeFrom);
            if (hazeHeight <= 0 || h <= 0) return extinction;
            double x = h / hazeHeight;
            return extinction * (x < 1e-4 ? 1 : (1 - Math.Exp(-x)) / x);
        }

        /// <summary>The eye's height (m) under which the fog is the tuned one: the chase camera's few metres over the field.</summary>
        public const double FogEyeFrom = 8;

        public static double WebFog(double visibility) => visibility > 0 ? Math.Sqrt(Hacs.Viewer.Env.EnvConfig.Air.Koschmieder / visibility / Hacs.Viewer.Env.EnvConfig.Air.FogMatch) : 0;

        /// <summary>
        /// The light a root's canopy lets through on the mean (its share open, <paramref name="lit"/>, at full; the rest at <paramref name="shade"/>): the family's sun and
        /// its air were tuned under it, so a place without the wood is lit by that mean (ShowcaseLook.GoboLit and GoboShade: the wood's 0.3 and 0.15 give 0.405).
        /// </summary>
        public static double CanopyMean(double lit, double shade) => Math.Min(1, Math.Max(0, lit + (1 - lit) * shade));

        /// <summary>
        /// The light on level ground as the director lights it (D40, by principle): the sun on the level (its strength, <paramref name="sun"/>, times the sine of its height),
        /// through what its cookie lets pass on the mean (<paramref name="through"/>: the canopy's <see cref="CanopyMean"/>, else 1), plus the sky's light from above
        /// (the ambient's up, <paramref name="skyUp"/>).
        /// </summary>
        public static double LevelLight(double sun, double elevationDegrees, double through, double skyUp) =>
            sun * Math.Max(0, Math.Sin(elevationDegrees * Math.PI / 180)) * through + Math.Max(0, skyUp);

        /// <summary>
        /// The exposure (EV) a place's light asks over its family's root's: incident metering, the camera stopped down as the light on the ground rises and opened as it
        /// falls, so that the same albedo reads the same (the open desert's sand at 0.4 as the Colosseum's). log2 of the root's level light over the place's; 0 where
        /// either is not known.
        /// </summary>
        public static double KeyEv(double rootLight, double placeLight) => rootLight > 0 && placeLight > 0 ? Math.Log(rootLight / placeLight, 2) : 0;

        /// <summary>
        /// The stops a place's haze takes off its exposure against its root's (<see cref="PlaceData.HazeStops"/>, the place's less the root's): what the page's meter does
        /// for a frame full of bright mist, which metering the light on the ground (<see cref="KeyEv"/>) cannot see. 0 where either is not in the open air.
        /// </summary>
        public static double HazeKeyEv(PlaceData root, PlaceData place) => root != null && place != null && root.Open && place.Open ? place.HazeStops - root.HazeStops : 0;

        /// <summary>
        /// The share of a place's open-air haze the showcase's own volumetric march may take (ShowcaseDirector: the look's air is a share of the env's haze): a family's
        /// march was tuned at its root's haze, so at a place whose haze is thicker it takes no more than the root's (the root's over the place's), and the open air's
        /// own haze, as the page draws it, is the rest. 1 at a haze no thicker than the root's, and wherever either is not in the open air.
        /// </summary>
        public static double MarchShare(PlaceData root, PlaceData place) =>
            root != null && place != null && root.Open && place.Open && place.HazeExtinction > root.HazeExtinction && place.HazeExtinction > 0 ? root.HazeExtinction / place.HazeExtinction : 1;
    }
}
