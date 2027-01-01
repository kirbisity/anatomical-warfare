using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Viewer.Env;

namespace Hacs.Viewer.Showcase.Places
{
    // The one weather (owner, 2026-12-18: "reuse the weather system for battles, do not create new ones each time"). The showcase has one weather system: the
    // flagship's open air and its look (sky, cloud, haze and fog, the light and its grade: PlaceLookResolver and PlaceLookApplier), its fall round the camera
    // (Fx/WeatherFx: rain, snow, ash) and its wind (the smoke's drift, the camps' cloth, the wood's grass). A place or a battle does not build weather of its
    // own: it picks a preset of that system. A preset is the system's parameters: an EnvWeather (ENV_WEATHER's shape: cloud cover and deck, gloom, the sun's
    // share, the visibility and haze height, the grade, the wind and gust, wet and snow lying, the fall) and, where the place's day moves with it, the day
    // the open air lights it by. Pure (no UnityEngine): the tests run in dotnet (unity/dotnet-places) and in the editor.

    /// <summary>
    /// A preset of the one weather system: what a place is seen under. <see cref="Weather"/> is the system's parameters; <see cref="Air"/> the place's open air where
    /// the source builds it inside the place's kit (Pyongyang's: places/pyongyang.js :2297, not exported), null where the open air has the place already; an
    /// <see cref="Overlay"/> preset is laid over the place's own data without the open air (the Last Night, whose look the night family's slice has not yet taken).
    /// </summary>
    public sealed class WeatherPreset
    {
        /// <summary>"place/name": the place the preset is made for and the content's weather key on it (custombattle.js `weathers[].key`).</summary>
        public string Key, Place, Name;
        /// <summary>The one system's parameters (sky, cloud, fog, light grade, wind, wet, snow lying, the fall).</summary>
        public EnvWeather Weather;
        /// <summary>The place's open air for this preset (its day by weather: `days`), or null: the open air's own place (EnvPlaces, PlaceLevels.TownPlace).</summary>
        public EnvPlace Air;
        /// <summary>Laid over the place's data as it is (no open air): its key light at <see cref="SunAzimuth"/>, <see cref="SunElevation"/>, the night's when <see cref="Night"/>.</summary>
        public bool Overlay, Night;
        /// <summary>(12-22) The hour the place was asked at (PlaceHours.Compose: "" where only a weather was), or null: a preset of a ground's own.</summary>
        public string Hour;
        public double SunAzimuth, SunElevation;
        /// <summary>The town kit's ground under it (CANAL_TOWN_WEATHER, PYONGYANG_WEATHER: wet, pools, snow lying, mist), or null.</summary>
        public TownWeatherEntry Ground;
    }

    /// <summary>
    /// The presets: a custom battle's weather key (level.Data["weather"]["town"]["name"], custombattle.js customLevel :303) to the one system's preset for its
    /// ground, the modes' town weathers, and the place's default (null: the place under its own weather, as the open air has it).
    /// </summary>
    public static class WeatherPresets
    {
        /// <summary>The content's weather key a level carries (custombattle.js :303 `weather: { town: { name } }`), read defensively: null where any step is missing or not a string.</summary>
        public static string KeyOf(LevelPlain data)
        {
            if (data == null) return null;
            LevelPlain name = data["weather"]["town"]["name"];
            return name.Kind == LevelPlain.Kinds.String ? name.Text() : null;
        }

        /// <summary>The preset a level's data picks for <paramref name="place"/>: its weather key's (<see cref="For"/>); the place's default where the key is missing or unknown.</summary>
        public static WeatherPreset ForLevel(string place, LevelPlain data) => For(place, KeyOf(data));

        /// <summary>The preset of <paramref name="key"/> on <paramref name="place"/> (one of <see cref="Keys"/>), or <see cref="Default"/> for a missing or unknown key.</summary>
        public static WeatherPreset For(string place, string key)
        {
            string ground = GroundOf(place);
            if (ground == null || string.IsNullOrEmpty(key)) return Default(place);
            foreach (WeatherPreset p in All(ground)) if (p.Name == key) return Retarget(p, place);
            return Default(place);
        }

        /// <summary>
        /// Dunnottar's storm (levelmode/stagelooks.js STAGE_LOOKS) as a preset of the one weather: the look <paramref name="look"/> (null: DEFAULT_STAGE_LOOK, the one a run
        /// starts in), its sun (az degrees from +x toward +z, as stagesky.js skyDirection), its fog as the open air's mist at the same thickness, its wet. Null for any
        /// other place or an unknown look.
        /// </summary>
        public static WeatherPreset Storm(string place, string look)
        {
            if (place != "dunnottar") return null;
            StageLookEntry s = PlaceLevels.StageLook(look ?? PlaceLevels.DefaultStageLook);
            if (s == null) return null;
            EnvWeather mist = EnvPlaces.Mist(s.FogNear, s.FogFar).With(null, null, "storm-" + s.Name);
            mist.Wet = s.Wet;
            return new WeatherPreset { Key = "dunnottar/" + s.Name, Place = "dunnottar", Name = s.Name, Weather = mist, Overlay = true, SunAzimuth = s.SunAz * Math.PI / 180, SunElevation = s.SunEl };
        }

        /// <summary>The place's default: null, the place under its own weather (PLACE_ENV's, a town kit's own, PLACE_LIGHT's mist): its look as it was before presets.</summary>
        public static WeatherPreset Default(string place) => null;

        /// <summary>The weather keys a place's ground offers presets for (the content's custom battle keys; the Last Night's "night" for Pyongyang), in the source's order.</summary>
        public static IReadOnlyList<string> Keys(string place)
        {
            var keys = new List<string>();
            string ground = GroundOf(place);
            if (ground != null) foreach (WeatherPreset p in All(ground)) keys.Add(p.Name);
            return keys;
        }

        /// <summary>The town whose weathers a place has: "pyongyang" for the walls and the town, "canaltown"; null for a place without weathers of its own.</summary>
        public static string GroundOf(string place) =>
            place == "pyongyang" || place == "pyongyangtown" ? "pyongyang" : place == "canaltown" ? "canaltown" : null;

        /// <summary>(12-22) The open air of a place the page's tables do not hold and the showcase stages under it: Pyongyang's, on both its stages, and the canal town's
        /// own (PlaceLevels.TownPlace), once the source's `jiangnan`, whose cards stood under the open air, is the same place; else null.</summary>
        public static EnvPlace AirOf(string place) => GroundOf(place) == "pyongyang" ? PyongyangAir : place == "canaltown" ? PlaceLevels.TownPlace(place) : null;

        // ---- the air's own distance: one number a weather ------------------------------------------------------------------------------------------------
        /// <summary>
        /// (owner, 12-26: "the air needs a slightly foggy feeling ... even in sunny weather a white, light blueish fog at a far distance") How much of what stands
        /// <see cref="AirAt"/> m off the air has taken, by day, in its place the sky's own light at the horizon that way: one number a weather, for every place
        /// and tier. A place whose tuned haze already takes more keeps its own (<see cref="AirMissing"/>). At 0.36 a man at 50 m has lost 7 in a hundred, a tree line
        /// at 300 m over a third, a ridge at 1 km three quarters. A weather's own name first, else the weather it is a town's variant of, else <see cref="AirElse"/>.
        /// </summary>
        public static readonly Dictionary<string, double> AirTaken = new Dictionary<string, double>
        {
            ["clear"] = 0.36, ["cloudy"] = 0.36, ["heavy"] = 0.32, ["overcast"] = 0.38, ["dust"] = 0.40, ["flurries"] = 0.40, ["showers"] = 0.42,
            ["rain"] = 0.48, ["snow"] = 0.48, ["rainstorm"] = 0.55, ["heavysnow"] = 0.58, ["mist"] = 0.60, ["fog"] = 0.65,
            ["canalmist"] = 0.55, ["canalshowers"] = 0.45, ["canalcloudy"] = 0.36,
            ["siegeclear"] = 0.36, ["siegemorning"] = 0.36, ["siegelate"] = 0.36, ["siegeovercast"] = 0.40, ["siegedawn"] = 0.45,
        };
        public const double AirAt = 300, AirElse = 0.34;

        /// <summary>
        /// How far a fair weather's air is led from the page's horizon to a white-blue away from the sun (envAirCool in HacsEnv.cginc: the land's haze and the dome's
        /// alike; the fog, which has one colour, as it is away from the sun). The dust, the grey and the wet weathers keep their own colour.
        /// </summary>
        public static readonly Dictionary<string, double> AirCoolness = new Dictionary<string, double> { ["clear"] = 0.85, ["cloudy"] = 0.7, ["siegeclear"] = 0.85, ["siegemorning"] = 0.7, ["canalcloudy"] = 0.6 };
        /// <summary>The white-blue (linear), its luma 1.</summary>
        public static readonly double[] AirCoolHue = { 0.855, 1.018, 1.242 };
        public static double AirCool(string weather) => weather != null && AirCoolness.TryGetValue(weather, out double c) ? c : 0;

        /// <summary>The air's least extinction under <paramref name="weather"/> (per metre, at the ground), its number times <paramref name="strength"/> (1: as it is).</summary>
        public static double AirLeast(string weather, double strength = 1)
        {
            double taken = weather != null && AirTaken.TryGetValue(weather, out double t) ? t : AirElse;
            return -Math.Log(1 - Math.Min(0.95, Math.Max(0, taken * strength))) / AirAt;
        }

        /// <summary>What is missing of <see cref="AirLeast"/> (per metre) where the place's haze and fog together take <paramref name="has"/> a metre already: never below 0.</summary>
        public static double AirMissing(string weather, double has, double strength = 1) => Math.Max(0, AirLeast(weather, strength) - Math.Max(0, has));

        /// <summary>A weather a preset names that the open air's tables do not hold (Pyongyang's own, made inside its kit), or null.</summary>
        public static EnvWeather Weather(string name)
        {
            foreach (EnvWeather w in Siege) if (w.Name == name) return w;
            return null;
        }

        private static WeatherPreset Retarget(WeatherPreset p, string place) =>
            p.Place == place ? p : new WeatherPreset { Key = place + "/" + p.Name, Place = place, Name = p.Name, Weather = p.Weather, Air = p.Air, Overlay = p.Overlay, Night = p.Night, SunAzimuth = p.SunAzimuth, SunElevation = p.SunElevation, Ground = p.Ground };

        private static List<WeatherPreset> All(string ground) => ground == "pyongyang" ? _pyongyang ??= MakePyongyang() : ground == "canaltown" ? _canal ??= MakeCanal() : new List<WeatherPreset>();

        private static List<WeatherPreset> _pyongyang, _canal;

        private static TownWeatherEntry GroundEntry(TownWeatherEntry[] table, string name)
        {
            foreach (TownWeatherEntry e in table) if (e.Name == name) return e;
            return null;
        }

        // ---- the canal town: places/canaltown.js CT_AIR.weathers { damp: 'canalmist', rain: 'canalshowers', dry: 'canalcloudy' }, on its own open air (PlaceLevels.TownPlace)

        private static List<WeatherPreset> MakeCanal()
        {
            var list = new List<WeatherPreset>();
            foreach ((string key, string air) in new[] { ("damp", "canalmist"), ("rain", "canalshowers"), ("dry", "canalcloudy") })
                list.Add(new WeatherPreset { Key = "canaltown/" + key, Place = "canaltown", Name = key, Weather = PlaceLevels.TownWeather(air), Ground = GroundEntry(PlaceLevels.CanalTownWeather, key) });
            return list;
        }

        // ---- Pyongyang: places/pyongyang.js's open air (:2297 `air`), ported. PYONGYANG_WEATHER's keys to the open air's weathers (`weathers`, :2371), the day's
        // other hours (PY_HOURS, `days`), the town's own weathers over ENV_WEATHER (`own`, :2373-2381). The night keeps the Last Night's look (PY_NIGHT laid over the
        // town's data: PlaceLevels.PyNight and its moon), as the resolver drew it before presets.

        /// <summary>places/pyongyang.js PY_DAY: the day the town is seen on (latitude, the sun's declination, the hour, the set's turn off north, degrees).</summary>
        public const double PyLatitude = 39.0, PyDeclination = -15.6, PyHour = 8.5, PyTurn = 25;

        /// <summary>places/pyongyang.js PY_HOURS: the same day at other hours.</summary>
        public const double PyDawn = 8, PyMorning = 10.5, PyLate = 15.5;   // (12-24: the page's 16.25 put the sun 9.3 degrees up behind this place's own mountains: the crags 2.5 km to the south-west stand 100 to 126 m over its ray from the fought ground, which lay in their shade whole. At 15.5 it is 16.6 degrees up, the morning's height, and clear of them)

        /// <summary>places/pyongyang.js pySunAt: the sun at <paramref name="hour"/> of PY_DAY in the open air's measure (azimuth rad from +x toward +z, elevation degrees).</summary>
        public static (double azimuth, double elevation) PySunAt(double hour)
        {
            const double r = Math.PI / 180;
            double lat = PyLatitude * r, dec = PyDeclination * r, h = 15 * (hour - 12) * r;
            double elevation = Math.Asin(Math.Sin(lat) * Math.Sin(dec) + Math.Cos(lat) * Math.Cos(dec) * Math.Cos(h));
            double bearing = Math.Atan2(Math.Sin(h), Math.Cos(h) * Math.Sin(lat) - Math.Tan(dec) * Math.Cos(lat));
            return (Math.PI / 2 + bearing - PyTurn * r, elevation / r);
        }

        /// <summary>places/pyongyang.js PY_GROUND_ALBEDO, PY_SHADE.sky, PY_MIST.</summary>
        private const double PyGroundAlbedo = 0.32, PyShadeSky = 0.7;
        private const int PyMist = 0xe6ecf2;

        /// <summary>`{ ...ENV_WEATHER[over], ...own, name }`: a weather of the town's own over one of ENV_WEATHER.</summary>
        private static EnvWeather Own(string name, string over, Action<EnvWeather> own)
        {
            EnvWeather w = (EnvLookup.Weather(over) ?? SiegeSnow()).With(null, null, name);
            own(w);
            return w;
        }

        private static EnvWeather SiegeSnow() => Own("siegesnow", "flurries", w =>
        {
            w.Grade = new EnvGrade { Contrast = 1.55, White = 4, Saturation = 1.0, Warmth = 0.0, Ev = -0.35, Split = 0.2 };
            w.Cover = 0.32; w.Deck = 0.7; w.Sun = 1; w.Gloom = 0.1; w.Fine = 0.3; w.Visibility = 1800; w.HazeHeight = 70; w.Glare = new[] { 2.2, 9 }; w.Shafts = 1.8;
            Fall(w, "snow", 1, new[] { 0.04, 0.16 }, 0.3, 12000);
        });

        private static readonly EnvWeather[] Siege =
        {
            SiegeSnow(),
            Own("siegedawn", "flurries", w =>
            {
                w.Grade = new EnvGrade { Contrast = 1.8, White = 4, Saturation = 0.92, Warmth = -0.14, Ev = -0.4 };
                w.Cover = 0.28; w.Deck = 0.8; w.Sun = 1; w.Gloom = 0; w.Fine = 0.1; w.Visibility = 1200; w.HazeHeight = 60; w.Glare = new[] { 2.8, 6.0 }; w.Tint = PyMist; w.Wind = 0.5; w.Gust = 0.05;
                Fall(w, null, null, null, null, null);
            }),
            Own("siegemorning", "flurries", w =>
            {
                w.Grade = new EnvGrade { Contrast = 0.95, Saturation = 0.95, Warmth = 0, Ev = 0.1 };
                w.Cover = 0.26; w.Deck = 0.6; w.Sun = 1; w.Gloom = 0; w.Fine = 1.6; w.Visibility = 35000; w.HazeHeight = 800;
                Fall(w, "snow", 1, new[] { 0.04, 0.16 }, 0.12, 12000);
            }),
            Own("siegelate", "flurries", w =>
            {
                w.Grade = new EnvGrade { Contrast = 1.75, White = 4, Saturation = 0.95, Warmth = 0.05, Ev = -0.4 };
                w.Cover = 0.25; w.Deck = 0.7; w.Sun = 1; w.Gloom = 0.1; w.Fine = 0.6; w.Visibility = 4000; w.HazeHeight = 150; w.Glare = new[] { 2.5, 7.0 };
                Fall(w, "snow", 1, new[] { 0.04, 0.16 }, 0.06, 12000);
            }),
            Own("siegeovercast", "snow", w =>
            {
                w.Grade = new EnvGrade { Contrast = 1.2, Saturation = 0.88, Warmth = -0.02, Ev = 0.3 };
                w.Gloom = 0.15; w.Visibility = 2500; w.HazeHeight = 800; w.Wind = 1.1; w.Gust = 0.1;
            }),
            Own("siegesnowhazy", "flurries", w =>
            {
                w.Grade = new EnvGrade { Contrast = 1.34, Saturation = 0.92, Warmth = -0.01, Ev = -0.9 };
                w.Cover = 0.5; w.Sun = 1; w.Gloom = 0.85; w.Visibility = 14000;
                Fall(w, "snow", 1, new[] { 0.04, 0.16 }, 0.12, 4000);
            }),
            // (12-22: the common weathers the source has none of, for any hour (PlaceHours.WeatherFor): Pyongyang's clear cold day with its snow lying and its morning mist in
            // the low ground; a snow day with the sun through it; a blizzard; a rainstorm)
            Own("siegeclear", "clear", w =>
            {
                w.Grade = new EnvGrade { Contrast = 1.35, Saturation = 0.95, Warmth = 0.0 };
                w.Cover = 0.22; w.Visibility = 14000; w.HazeHeight = 300; w.Snow = 0.62;
            }),
            Own("siegemist", "siegesnow", w =>
            {
                w.Cover = 0.3; w.Visibility = 520; w.HazeHeight = 34; w.Wind = 0.4; w.Gust = 0;
                Fall(w, null, null, null, null, null);
            }),
            Own("snowday", "flurries", w => { w.Cover = 0.45; w.Visibility = 2600; w.HazeHeight = 160; w.Sun = 0.95; w.Gloom = 0.2; }),
            Own("blizzard", "snow", w => { w.Visibility = 260; w.HazeHeight = 400; w.Gloom = 0.75; w.Wind = 2.4; w.Gust = 0.35; w.FallShare = 1; }),
            // (Christmas Eve, 12-24: the common snow three times as thick, on a fresher wind, the flakes near the lens larger (WeatherFx.Set); the far town still seen through it)
            Own("heavysnow", "snowday", w => { w.Cover = 1; w.Sun = 0.55; w.Gloom = 0.3; w.Visibility = 1200; w.Wind = 2.2; w.Gust = 0.25; w.FallShare = 3; }),
            Own("rainstorm", "rain", w => { w.Visibility = 450;   /* (12-25, was 1500: the hills stood clear; lost in the veil from some 300 m, the wood at a hundred half. UNSEEN) */ w.Gloom = 0.9; w.Wind = 2.3; w.Gust = 0.35; w.FallShare = 1; }),
        };

        // (`fall: { kind, share, under, least, thick }`, or `fall: null`: none)
        private static void Fall(EnvWeather w, string kind, double? share, double[] under, double? least, double? thick)
        {
            w.FallKind = kind; w.FallShare = share; w.FallUnder = under; w.FallLeast = least; w.FallThick = thick;
        }

        /// <summary>Pyongyang's open air (places/pyongyang.js :2298 `air.description`): PY_SUN, a continental winter's 25 km, a third of the sky in cloud, the ground's albedo, the other hours' days.</summary>
        public static EnvPlace PyongyangAir => _pyAir ??= MakePyongyangAir();
        private static EnvPlace _pyAir;

        private static EnvPlace MakePyongyangAir()
        {
            EnvPlace Day(double hour, double? meterSky, string weather)
            {
                (double az, double el) = PySunAt(hour);
                return new EnvPlace { Key = "pyongyang", Own = true, Weather = weather, OwnWeather = Weather(weather), SunAzimuth = az, SunElevation = el, AirVisibility = 25000, AirHazeHeight = 900, CloudCover = 0.35, MeterSky = meterSky, GroundAlbedo = PyGroundAlbedo };
            }
            EnvPlace own = Day(PyHour, null, "siegesnow");
            own.Days = new Dictionary<string, EnvPlace>
            {
                ["siegedawn"] = Day(PyDawn, PyShadeSky, "siegesnow"),
                ["siegesnow"] = Day(PyHour, PyShadeSky, "siegesnow"),
                ["siegemorning"] = Day(PyMorning, null, "siegesnow"),
                ["siegelate"] = Day(PyLate, null, "siegesnow"),
                // (12-22: the Last Night on the same town: PY_NIGHT's moon in the open air's night, no longer laid over the town's day)
                ["siegenight"] = Day(PyHour, null, "siegesnow").AtHour(PlaceLevels.PyNightMoon.Azimuth, PlaceLevels.PyNightMoon.Elevation,
                    new EnvNight { MoonAzimuth = PlaceLevels.PyNightMoon.Azimuth, MoonElevation = PlaceLevels.PyNightMoon.Elevation, MoonPhase = 0.47 }),
            };
            return own;
        }

        private static List<WeatherPreset> MakePyongyang()
        {
            var list = new List<WeatherPreset>();
            // (`weathers: { snow: 'siegesnow', dawn: 'siegedawn', morning: 'siegemorning', late: 'siegelate', overcast: 'siegeovercast', hazy: 'siegesnowhazy', night: 'siegenight', bare: 'clear' }`)
            foreach ((string key, string air) in new[] { ("snow", "siegesnow"), ("dawn", "siegedawn"), ("morning", "siegemorning"), ("late", "siegelate"), ("overcast", "siegeovercast"), ("hazy", "siegesnowhazy"), ("bare", "clear") })
                list.Add(new WeatherPreset { Key = "pyongyang/" + key, Place = "pyongyang", Name = key, Weather = Weather(air) ?? EnvLookup.Weather(air), Air = PyongyangAir, Ground = GroundEntry(PlaceLevels.PyongyangWeather, key) });
            // (Unity's own: the common heavy snow, on the town's ground as its snow showers have it)
            list.Add(new WeatherPreset { Key = "pyongyang/heavysnow", Place = "pyongyang", Name = "heavysnow", Weather = Weather("heavysnow"), Air = PyongyangAir, Ground = GroundEntry(PlaceLevels.PyongyangWeather, "snow") });
            list.Add(new WeatherPreset
            {
                Key = "pyongyang/night", Place = "pyongyang", Name = "night", Weather = PlaceLevels.PyNight, Air = PyongyangAir, Night = true, Ground = GroundEntry(PlaceLevels.PyongyangWeather, "night"),
            });
            return list;
        }
    }
}
