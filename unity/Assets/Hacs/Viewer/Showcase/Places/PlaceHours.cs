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

        // ---- the hour's light

        /// <summary>
        /// What an asked hour does to the frame against the day the place's look was tuned under (<see cref="LightOf"/>): the exposure's stops, and the gains of the
        /// dome's own sky and of a photographed one. <see cref="None"/> at the battle's own hour, by night (its finish is its own) and where nothing was asked.
        /// </summary>
        public struct HourLight
        {
            public double Stops, Dome, Map;
            /// <summary>The sky on the screen against the tuned day's, before the ceiling (<see cref="SkyMost"/>): what <see cref="Dome"/> holds back.</summary>
            public double SkyAsked;
            public static HourLight None => new HourLight { Stops = 0, Dome = 1, Map = 1, SkyAsked = 1 };
        }

        /// <summary>The most and the least an hour's sky may stand to the tuned day's on the screen, the stops an hour may take off the exposure or add to it, and the share of a lower sun's lost stops it takes at the least.</summary>
        public const double SkyMost = 1.25, SkyLeast = 0.5, StopsLeast = -1.6, StopsMost = 0.5, LowSun = 0.5;

        /// <summary>
        /// (the meadow's dusk under its storm deck, seen live: the sky near black, the men hard to read) Under a closed dark sky (<see cref="Dark"/>) an hour takes
        /// <see cref="DarkStops"/> of its stops' floor at the least, and its sky stands no lower than <see cref="SkyLeastDark"/> of the tuned day's: the day is dark
        /// there already. And the ground the men stand on, as the page shows it (<see cref="Shown"/>), is never taken under <see cref="GroundLeast"/> by an hour: a day
        /// already under it keeps its own brightness.
        /// </summary>
        public const double DarkStops = 0.5, SkyLeastDark = 0.85, GroundLeast = 0.05;

        /// <summary>
        /// The shared night (PlaceWeatherLook.BlueHour) was tuned on the Edo mansion's snow; on a bare ground (the steppe, grass) the same grade leaves the men unreadable
        /// away from the torches. An asked night under that finish is lifted by the stops its ground reflects less than the mansion's snow, <see cref="NightMost"/> at the
        /// most, and not at all under <see cref="NightFrom"/>: a snow ground and a place with its own night finish (PlaceWeatherLook.Nights) are as tuned.
        /// </summary>
        public const double NightMost = 1.5, NightFrom = 0.3;
        public const string NightTunedAt = "edoMansion";

        /// <summary>How closed and dark the sky of <paramref name="d"/> is, 0 to 1: its lid or its cloud's cover (the meadow's storm deck is broken: lid 0.07, cover 0.72) times its weather's gloom.</summary>
        public static double Dark(PlaceData d) => d?.Weather == null ? 0 : Math.Max(0, Math.Min(1, Math.Max(d.Lid, d.Cover) * d.Weather.Gloom));

        /// <summary>The ground of <paramref name="d"/> as the page shows it (linear, 0.18 a mid grey): its tone's ground under its meter and its grade's stops.</summary>
        public static double Shown(PlaceData d) => d?.Day == null || d.Weather == null ? 0 : See(d).Ground * Math.Pow(2, d.Ev);


        /// <summary>
        /// (final, the shared hours) The light of <paramref name="at"/> (a place at an asked hour) against <paramref name="tuned"/> (the same place at the hour its look was
        /// tuned under: its battle's own, under the same weather). The director keys every place for the light on its level ground (PlaceLookApplier.KeyFor), and holds
        /// the sky and the fill to its sun on the level as the page's stand to its own (ShowcaseDirector.Balanced, the dome's gain): right for the day a look was tuned
        /// at, but as the sun falls the level ground is lit by the sky alone, the key holds that ground at the day's brightness, and the sky that lights it is drawn many
        /// times over the day's (Tumu's dusk: the dome 18 times its day's, a yellow sheet; its late afternoon near white). The page does not: its meter adapts only part
        /// of the way (EnvToneMath.Meter), so its ground is darker at a low sun. Here the hour's part of that:
        ///   Stops  the ground as the page shows it (its ground's light times its meter's exposure) at the hour over the tuned day's, in stops;
        ///   Dome   the dome's own sky held to <see cref="SkyMost"/> times the tuned day's on the screen;
        ///   Map    a photographed sky (PlaceWeatherLook.SkyMapPath), which does not dim of itself, taken the way the page's own sky goes, under the same ceiling.
        /// </summary>
        public static HourLight LightOf(PlaceData tuned, PlaceData at)
        {
            if (tuned?.Day == null || at?.Day == null || tuned.Weather == null || at.Weather == null || tuned.Night || at.Night || ReferenceEquals(tuned, at)) return HourLight.None;
            Seen a = See(tuned), b = See(at);
            if (!(a.Ground > 1e-9) || !(b.Ground > 1e-9) || !(a.Level > 1e-9) || !(b.Level > 1e-9) || !(a.Sky > 1e-9) || !(b.Sky > 1e-9)) return HourLight.None;
            double stops = Math.Log(b.Ground / a.Ground, 2);
            // (under a closed sky the page's cloud is as bright at dusk as at noon and its meter takes the rest back: the meadow's overcast dusk stood 0.04 of a stop
            // under its day. A sun lower than the tuned day's takes at least half the stops its light on the level loses)
            const double r = Math.PI / 180;
            double low = Math.Sin(Math.Max(1, tuned.SunElevation) * r) / Math.Sin(Math.Max(1, at.SunElevation) * r);
            if (low > 1) stops = Math.Min(stops, -LowSun * Math.Log(low, 2));
            double dark = Dark(at);
            stops = Math.Max(StopsLeast * (1 - (1 - DarkStops) * dark), Math.Min(StopsMost, stops));
            // (the men's ground kept readable: no hour takes it under GroundLeast; where the tuned day is under it already, the day's own)
            double shown = a.Ground * Math.Pow(2, tuned.Ev);
            if (stops < 0) stops = Math.Max(stops, Math.Min(0, Math.Log(GroundLeast / shown, 2)));
            // (the dome's own sky on the screen: the page's sky over its light on the level, as the director's balance and key draw it, under the hour's exposure)
            double sky = b.Sky / b.Level / (a.Sky / a.Level) * Math.Pow(2, stops);
            // (seen live: Tumu's dusk at 2 stops under with its sky at 0.27 of the day's was a dark teal lid over a near-black field; a dusk's sky is the brightest thing in it)
            double held = Math.Max(SkyLeast + (SkyLeastDark - SkyLeast) * dark, Math.Min(SkyMost, sky));
            return new HourLight { Stops = stops, SkyAsked = sky, Dome = held / sky, Map = held * b.Level / (a.Level * Math.Pow(2, stops)) };
        }

        private struct Seen { public double Ground, Level, Sky, Raw; }

        // (the ground as the page shows it (linear: its tone's ground times its meter), its light on the level and the mean of its sky's upper half (both display))
        private static Seen See(PlaceData d)
        {
            EnvAirState air = EnvAir.State(d.Day, d.Weather);
            EnvTone tone = EnvToneMath.Of(air, d.Weather, d.Day);
            double open = d.Day.MeterSky ?? 1, level = 0, sky = 0, weight = 0;
            double[] w = { 0.2126, 0.7152, 0.0722 }, rgb = new double[3];
            for (int c = 0; c < 3; c++) level += w[c] * (air.SunColour[c] * Math.Max(0, air.Sun[1]) + air.SkyLight[c] * open);
            const int rows = 8, columns = 16;
            for (int i = 0; i < rows; i++)
            {
                double th = (i + 0.5) / rows * Math.PI / 2, ring = Math.Sin(th);
                for (int j = 0; j < columns; j++)
                {
                    double ph = (j + 0.5) / columns * 2 * Math.PI;
                    EnvAir.SkyAt(air, Math.Sin(th) * Math.Cos(ph), Math.Cos(th), Math.Sin(th) * Math.Sin(ph), rgb);
                    sky += (w[0] * rgb[0] + w[1] * rgb[1] + w[2] * rgb[2]) * ring;
                    weight += ring;
                }
            }
            return new Seen { Ground = tone.Ground * Math.Pow(2, d.MeterStops), Level = level, Sky = sky / weight, Raw = tone.Ground };
        }

        /// <summary>
        /// The hour's light for <paramref name="place"/> resolved <paramref name="at"/> an asked hour, <paramref name="own"/> its battle's own look: against its own day
        /// under the weather asked, or, where its own is a night (Edo's mansion), against its morning.
        /// </summary>
        public static HourLight LightFor(string place, string hour, string weather, ResolvedLook own, ResolvedLook at)
        {
            if (hour == null || at?.Data == null || own?.Data == null) return HourLight.None;
            if (hour == "night")
            {
                // (an asked night only: Tumu's and the meadow's bare ground under the night's grade drew near black, the men unreadable away from the torches; a
                // battle's own night (Edo's snow under its lamps) is as tuned)
                HourLight lift = HourLight.None;
                PlaceData snow = PlaceLookResolver.Resolve(NightTunedAt)?.Data;
                if (!at.Data.Night || at.Data.Day == null || at.Data.Weather == null || snow?.Day == null || !snow.Night || PlaceWeatherLook.Nights.ContainsKey(place) || at.Data.WeatherName == "heavysnow") return lift;
                double here = See(at.Data).Raw, there = See(snow).Raw;
                double stops = here > 1e-9 && there > 1e-9 ? Math.Log(there / here, 2) : 0;
                if (stops >= NightFrom) lift.Stops = Math.Min(NightMost, stops);
                return lift;
            }
            return LightOf(TunedFor(place, weather, own), at.Data);
        }

        /// <summary>The day an asked hour at <paramref name="place"/> is measured against: its own under the weather asked; where that is a night, its morning.</summary>
        public static PlaceData TunedFor(string place, string weather, ResolvedLook own)
        {
            if (own?.Data == null) return null;
            PlaceData tuned = own.Data;
            if (weather != null && Compose(place, null, weather, own.Data.Weather) is WeatherPreset under) tuned = PlaceLookResolver.ResolvePreset(place, under, own.Tier).Data;
            if (tuned == null || tuned.Night || tuned.Day == null || tuned.Weather == null || Nocturnal(tuned.Weather))
                tuned = Compose(place, "morning", weather, own.Data.Weather) is WeatherPreset morning ? PlaceLookResolver.ResolvePreset(place, morning, own.Tier).Data : null;
            return tuned;
        }

        // ---- the lamps

        public static bool LowSunSky = true;
        public static string LowSunSkyPath = "Assets/ThirdParty/PolyHaven/kloofendal_48d_partly_cloudy_puresky/kloofendal_48d_partly_cloudy_puresky_4k.hdr";
        public static float LowSunSkyU = 0.595f, LowSunSkyEl = 48f, LowSunSkyGain = 2f;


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
            // (the meadow's dusk: its storm deck's picture drew near black at a low sun. Where LowSunSky is on, the storm's finish at dawn and dusk takes a lighter
            // broken-cloud picture already in the project (the canal's morning's); a line of data; seen live at dusk at gain 2, dawn not seen)
            if (LowSunSky && look.Name == PlaceWeatherLook.StormBreak.Name && (r.Preset.Hour == "dawn" || r.Preset.Hour == "dusk"))
            {
                at.SkyMapPath = LowSunSkyPath; at.SkyMapSunU = LowSunSkyU; at.SkyMapSunEl = LowSunSkyEl; at.SkyMapGain = LowSunSkyGain;
            }
            at.Lamps *= lit;
            at.Glow *= 0.04f + 0.96f * lit;
            at.Torches *= 0.35f + 0.65f * lit;
            return at;
        }
    }
}
