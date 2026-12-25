using System;
using System.Collections.Generic;
using Hacs.Viewer.Env;

namespace Hacs.Viewer.Showcase.Places
{
    // The hour (owner, 2026-12-22: "the same location has day and night so the weather is also modularized or configurable"). A place's look is three independent settings:
    //   the place    its town, its ground, a small tune of colour and light (PlaceWeatherLook.Tunes);
    //   the hour     where the sun stands, or the moon and its night (this file): from the place's own sky (its latitude, season and the way its sun crosses), so
    //                every place has every hour and none forks for its night;
    //   the weather  cloud, fall, haze, wetness (the one weather's EnvWeather: a ground's own of WeatherPresets, or one of the six every place knows, below).
    // Compose puts the three together as a WeatherPreset, which the resolver takes as it takes any other: nothing else in the showcase knows an hour was picked. With
    // no hour and no weather picked nothing here is asked and every place is as it was (PlaceDefaultsTests). A picture only: the sim is never told. Pure (no UnityEngine).

    /// <summary>The hours of the day and the six common weathers, and a place under any pair of them as a preset of the one weather.</summary>
    public static class PlaceHours
    {
        /// <summary>The hours a battle may be seen at, in the day's order (Prefs' BattleSky.Hours: the menu's).</summary>
        public static readonly string[] Hours = { "dawn", "morning", "noon", "late", "dusk", "night" };

        /// <summary>The weathers every place knows by name; a ground's own (WeatherPresets.Keys) go before them.</summary>
        public static readonly string[] Weathers = { "clear", "overcast", "snow", "mist", "rain", "storm" };

        /// <summary>The hour and the weather asked of every place now, over a battle's own (the player's -hacsHour and -hacsWeather, the live tuner's knobs of these names); null: none asked.</summary>
        public static string Hour, Weather;

        /// <summary>(final, the coastal fort) The cloud's cover on a fair day (the weather "fair": small clouds in a blue sky).</summary>
        public static double FairCover = 0.3;

        /// <summary>Take <c>-hacsHour night</c> and <c>-hacsWeather snow</c> from a command line; a name that is neither is left out and returned.</summary>
        public static string ReadArgs(string[] args)
        {
            string unknown = null;
            for (int i = 0; args != null && i + 1 < args.Length; i++)
            {
                if (args[i] == "-hacsHour") { if (Array.IndexOf(Hours, args[i + 1]) >= 0) Hour = args[i + 1]; else unknown = args[i + 1]; }
                if (args[i] == "-hacsWeather") Weather = args[i + 1];
            }
            return unknown;
        }

        /// <summary>The open air a place is staged under: the page's (PLACE_ENV), or Pyongyang's own; null where the open air does not draw it (a hall, the quay, a town kit's light alone).</summary>
        public static EnvPlace AirOf(string place)
        {
            place = Hacs.Prefs.PlaceAlias.Of(place);
            return EnvPlaces.Place(place) ?? WeatherPresets.AirOf(place);
        }

        /// <summary>Whether an hour can be picked for <paramref name="place"/>: it stands under the open air. (The Colosseum's arena light is its own, tuned to its one hour.)</summary>
        public static bool Offers(string place) => place != null && place != "colosseum" && AirOf(place) != null;

        /// <summary>Whether <paramref name="weather"/> suits <paramref name="place"/>: snow falls and lies where the ground is a winter's, rain anywhere in the open.</summary>
        public static bool Offers(string place, string weather) =>
            Offers(place) && (WeatherPresets.Keys(place) is IReadOnlyList<string> own && Contains(own, weather) || Array.IndexOf(Weathers, weather) >= 0 && (weather != "snow" || Wintry(place)));

        private static bool Contains(IReadOnlyList<string> list, string key) { foreach (string k in list) if (k == key) return true; return false; }

        /// <summary>A place whose ground is laid in snow (PlaceDress).</summary>
        public static bool Wintry(string place) => WeatherPresets.GroundOf(place) == "pyongyang" || place == "edoMansion";

        // ---- the sun

        /// <summary>A place's sky: its latitude, the season's declination of the sun (degrees), and how far its frame is turned from the north (radians, the open air's measure).</summary>
        public struct Sky { public double Latitude, Declination, Turn; }

        /// <summary>
        /// The sky <paramref name="air"/>'s own sun stands in: Pyongyang's as the source has it (PY_DAY); any other place's a temperate spring's, raised to a summer's where its
        /// own sun is higher than that sky's noon, and turned so that its own sun is on the arc, in the morning.
        /// </summary>
        public static Sky SkyOf(string place, EnvPlace air)
        {
            const double r = Math.PI / 180;
            if (WeatherPresets.GroundOf(place) == "pyongyang") return new Sky { Latitude = WeatherPresets.PyLatitude, Declination = WeatherPresets.PyDeclination, Turn = -WeatherPresets.PyTurn * r };
            var sky = new Sky { Latitude = 36 };
            double own = Math.Max(1, Math.Min(85, air.Night != null ? 20 : air.SunElevation));
            sky.Declination = Math.Max(0, own + 2 - (90 - sky.Latitude));
            sky.Turn = air.SunAzimuth - On(sky, own, true);
            return sky;
        }

        /// <summary>The azimuth (the open air's measure, rad) at which the sky's sun stands <paramref name="elevation"/> degrees up, before noon or after.</summary>
        private static double On(Sky sky, double elevation, bool morning)
        {
            const double r = Math.PI / 180;
            double lat = sky.Latitude * r, dec = sky.Declination * r;
            double c = (Math.Sin(elevation * r) - Math.Sin(lat) * Math.Sin(dec)) / (Math.Cos(lat) * Math.Cos(dec));
            double h = Math.Acos(Math.Max(-1, Math.Min(1, c))) * (morning ? -1 : 1);
            return Math.PI / 2 + Math.Atan2(Math.Sin(h), Math.Cos(h) * Math.Sin(lat) - Math.Tan(dec) * Math.Cos(lat)) + sky.Turn;
        }

        /// <summary>Where the sun stands at <paramref name="hour"/> over <paramref name="place"/> (azimuth rad, elevation degrees); by night, where it stood at dusk.</summary>
        public static (double azimuth, double elevation) SunAt(string place, EnvPlace air, string hour)
        {
            Sky sky = SkyOf(place, air);
            double noon = 90 - sky.Latitude + sky.Declination;
            double el = hour == "dawn" ? 6 : hour == "morning" ? Math.Min(24, noon * 0.6) : hour == "noon" ? noon - 0.01 : hour == "late" ? Math.Min(15, noon * 0.42) : 2.5;
            return (On(sky, el, hour == "dawn" || hour == "morning"), el);
        }

        /// <summary>The night of a place: the moon where its own night has it (Edo's, the Last Night's), else on the side its sun stands by day, 34 degrees up as Edo's.</summary>
        private static EnvNight NightOf(string place, EnvPlace air)
        {
            if (air.Night != null) return air.Night;
            EnvNight edo = EnvPlaces.Place("edoMansion").Night;
            bool town = WeatherPresets.GroundOf(place) == "pyongyang";
            return new EnvNight { MoonAzimuth = town ? PlaceLevels.PyNightMoon.Azimuth : air.SunAzimuth, MoonElevation = town ? 24 : edo.MoonElevation, MoonPhase = edo.MoonPhase };
        }

        // ---- the weather

        /// <summary>The weather <paramref name="key"/> names on <paramref name="place"/>: its ground's own of that name, else one of the six; null for no such name.</summary>
        public static EnvWeather WeatherFor(string place, string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (WeatherPresets.For(place, key)?.Weather is EnvWeather own) return own;
            bool town = WeatherPresets.GroundOf(place) == "pyongyang", winter = Wintry(place);
            switch (key)
            {
                case "clear": return town ? WeatherPresets.Weather("siegeclear") : EnvLookup.Weather("clear");
                case "overcast": return EnvLookup.Weather("overcast");
                case "mist": return town ? WeatherPresets.Weather("siegemist") : EnvLookup.Weather("mist").With(420, null);
                case "rain": return EnvLookup.Weather("rain");
                case "snow": return WeatherPresets.Weather("snowday");
                case "heavysnow": return WeatherPresets.Weather("heavysnow");   // (by name only, not on the menu's six)
                case "storm": return WeatherPresets.Weather(winter ? "blizzard" : "rainstorm");
                // (final, the coastal fort: two skies any place may be asked for by name, not on the menu's six: the storm breaking (the meadow's own weather: a dark deck,
                // low gold light through its gaps; its finish is PlaceWeatherLook.StormBreak everywhere) and a fair day of small clouds)
                // (pass 2: the sea's storm, its sun behind the fort, on the coasts alone; elsewhere the shared storm as it was, by its own name)
                case "stormbreak": return System.Array.IndexOf(PlaceWeatherLook.Coasts, place) >= 0 ? EnvLookup.Weather("heavy").With(null, null, "stormbreak") : EnvLookup.Weather("heavy");
                // (the meadow's variants: the morning after a night of rain, Agincourt's own day: an overcast's weather under PlaceWeatherLook.AfterRain)
                case "afterrain": { EnvWeather wet = EnvLookup.Weather("overcast").With(null, null, "afterrain"); wet.Wet = 1; return wet; }
                case "fair": { EnvWeather days = EnvPlaces.Place(place)?.OwnWeather; EnvWeather fair = (days != null && days.Name == "clear" ? days : EnvLookup.Weather("clear")).With(null, null, "fair"); fair.Cover = FairCover; fair.Wind = 1.15; return fair; }
                default: return null;
            }
        }

        // (a weather by night is metered as the open air's own night is: Edo's grade; its sun's share is the moon's)
        private static EnvWeather ByNight(EnvWeather w)
        {
            if (Nocturnal(w)) return w;
            EnvWeather edo = EnvPlaces.Place("edoMansion").OwnWeather, night = w.With(null, Math.Min(w.Sun, edo.Sun));
            night.Grade = edo.Grade;
            night.Gloom = edo.Gloom;
            return night;
        }

        private static bool Nocturnal(EnvWeather w) => w.Grade?.Ev is double ev && ev < -2;

        // ---- the three together

        /// <summary>
        /// <paramref name="place"/> at <paramref name="hour"/> under <paramref name="weather"/> as a preset of the one weather. No hour: the day the weather has there. No weather, or
        /// a name nothing knows: <paramref name="now"/>, the weather it is under already (a battle card's, its own). Null where the open air does not draw the place.
        /// </summary>
        public static WeatherPreset Compose(string place, string hour, string weather, EnvWeather now = null)
        {
            EnvPlace air = AirOf(place);
            if (air == null) return null;
            if (hour != null && Array.IndexOf(Hours, hour) < 0) hour = null;
            WeatherPreset own = WeatherPresets.For(place, weather);
            EnvWeather w = WeatherFor(place, weather) ?? now ?? air.OwnWeather;
            EnvPlace day = EnvPlaces.Day(air, w);
            if (hour == "night")
            {
                (double az, double el) = SunAt(place, air, "dusk");
                w = ByNight(w);
                EnvNight moon = day.Night ?? NightOf(place, air);
                // (heavy snow falls from a closed sky: no stars, and the moon only a glow in the cloud)
                if (w.Name == "heavysnow") moon = new EnvNight { MoonAzimuth = moon.MoonAzimuth, MoonElevation = moon.MoonElevation, MoonPhase = moon.MoonPhase, MoonSize = moon.MoonSize, MoonBright = 0.12 * (moon.MoonBright ?? 1), Clouds = moon.Clouds, Stars = 0, Light = moon.Light, Fill = moon.Fill, Sky = moon.Sky };
                day = day.AtHour(az, el, moon);
            }
            else if (hour != null)
            {
                (double az, double el) = SunAt(place, air, hour);
                // (a place whose own weather is a night's, its grade with it, by day is under the same weather as any other day has it)
                if (Nocturnal(w)) w = Wintry(place) ? WeatherPresets.Weather("snowday") : EnvLookup.Weather(air.Weather) ?? w;
                day = day.AtHour(az, el, null);
            }
            else if (WeatherFor(place, weather) == null) return null;   // (nothing was asked that is known: the place as it is)
            return new WeatherPreset
            {
                Key = place + "/" + (hour ?? "day") + "+" + (weather ?? w.Name), Place = place, Name = weather ?? w.Name, Weather = w, Air = day, Hour = hour ?? "", Night = day.Night != null, Ground = own?.Ground,
            };
        }

        // ---- the lamps

        /// <summary>The share (0..1) of the windows and lamps lit in the light <paramref name="d"/> describes: most by night, some at dawn and dusk and under a black sky, none in a clear day.</summary>
        public static double Lit(PlaceData d)
        {
            if (d == null || !d.HasSun) return 0;
            if (d.Night) return 0.6;
            double low = 1 - Math.Max(0, Math.Min(1, (d.SunElevation - 2.5) / 7.5));
            return Math.Max(0.5 * low, d.Weather != null && d.Weather.Gloom > 0.6 && d.Cover > 0.85 ? 0.18 : 0);
        }

        /// <summary>
        /// A finish with its lamps, its lit paper and its torches at the hour's own strength, where an hour or a weather was asked (<see cref="Compose"/>): out by day, half at dusk,
        /// the blue hour's by night. Any other look, and none, as it is.
        /// </summary>
        public static PlaceWeatherLook Lamped(PlaceWeatherLook look, ResolvedLook r)
        {
            if (look == null || r?.Preset?.Hour == null || r.Data.Night) return look;
            float lit = (float)Math.Min(1, 2 * Lit(r.Data));
            PlaceWeatherLook at = look.Copy();
            at.Lamps *= lit;
            at.Glow *= 0.04f + 0.96f * lit;
            at.Torches *= 0.35f + 0.65f * lit;
            return at;
        }
    }
}
