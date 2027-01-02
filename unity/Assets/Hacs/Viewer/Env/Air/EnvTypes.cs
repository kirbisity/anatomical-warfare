using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Env
{
    // The shapes EnvConfig.g.cs (unity/Tools~/gen-envconfig.mjs) fills: a weather (config.js ENV_WEATHER, with a place's `weatherHere` laid over it), a
    // place's description as far as the air reads it, and probe-lite's skies and halls. A null is a key the JS leaves out or sets to null.

    /// <summary>A weather's `grade` (what its picture differs by from ENV.tone.grade): a null is left to the default.</summary>
    public sealed class EnvGrade
    {
        public double? Ev, Contrast, Saturation, White, Warmth, Split, Bloom, BloomFrom;
    }

    /// <summary>An ENV_WEATHER entry (with the place's `weatherHere` over it where it is a place's own weather).</summary>
    public sealed class EnvWeather
    {
        public string Name;
        public EnvGrade Grade;
        public double Fine, Gloom, Sun, Wind, Gust, Wet, Snow;
        public double? Cover, Deck, Visibility, HazeHeight, Shafts;
        public int? Tint;
        public double[] Glare, Beam;
        public string FallKind;
        public double? FallShare, FallLeast, FallThick;
        public double[] FallUnder;

        /// <summary>This weather with a visibility and a sun of its own (a level's mist: index.js envWeatherOf).</summary>
        public EnvWeather With(double? visibility, double? sun, string name = null)
        {
            var w = (EnvWeather)MemberwiseClone();
            if (visibility.HasValue) w.Visibility = visibility;
            if (sun.HasValue) w.Sun = sun.Value;
            if (name != null) w.Name = name;
            return w;
        }

        /// <summary>(live10) This weather with its cloud's cover times <paramref name="gain"/> over <paramref name="placeCover"/> (the place's, where the weather has none).</summary>
        public EnvWeather Clouded(double gain, double placeCover)
        {
            var w = (EnvWeather)MemberwiseClone();
            w.Cover = System.Math.Max(0, System.Math.Min(1, (Cover ?? placeCover) * gain));
            return w;
        }
    }

    /// <summary>A place's `night` (air.js envNightOf, over ENV.night): a null is left to ENV.night's.</summary>
    public sealed class EnvNight
    {
        public double? MoonAzimuth, MoonElevation, MoonPhase, MoonSize, MoonBright, Clouds, Stars;
        public double[] Light, Fill, Sky;
    }

    /// <summary>A place's description (PLACE_ENV) as far as the air reads it; <see cref="Other"/>, <see cref="Days"/> and <see cref="Variants"/> are whole descriptions (the JS's shallow merges done).</summary>
    public sealed class EnvPlace
    {
        public string Key;
        public bool Own;
        public string Weather;
        /// <summary>The place's own weather as it is on it (`{ ...ENV_WEATHER[weather], ...weatherHere }`).</summary>
        public EnvWeather OwnWeather;
        public double SunAzimuth, SunElevation, AirVisibility, AirHazeHeight, CloudCover;
        public double? CloudDeck, MeterSky, MeterAlbedo, MeterFrame, GroundAlbedo;
        public double[] GroundCast;
        public EnvNight Night;
        public string OtherThan;
        public EnvPlace Other;
        public Dictionary<string, EnvPlace> Days, Variants;

        /// <summary>(round 2) This day with its sun turned <paramref name="degrees"/> round the up axis (the showcase's place tune: the meadow's break faced from its views).</summary>
        public EnvPlace SunTurned(double degrees)
        {
            var p = (EnvPlace)MemberwiseClone();
            p.SunAzimuth += degrees * System.Math.PI / 180.0;
            return p;
        }

        /// <summary>(12-22) This place at another hour: its sun (or by <paramref name="night"/> its moon and stars) there, one day whatever the weather.</summary>
        public EnvPlace AtHour(double sunAzimuth, double sunElevation, EnvNight night)
        {
            var p = (EnvPlace)MemberwiseClone();
            p.SunAzimuth = sunAzimuth;
            p.SunElevation = sunElevation;
            p.Night = night;
            p.Other = null; p.OtherThan = null; p.Days = null; p.Variants = null;
            return p;
        }

        /// <summary>(1-2) This day to a meter that reads open land under the whole sky, whatever the place tells it of its own ground and walls.</summary>
        public EnvPlace OpenToTheMeter()
        {
            if (MeterSky == null && MeterAlbedo == null && MeterFrame == null) return this;
            var p = (EnvPlace)MemberwiseClone();
            p.MeterSky = null; p.MeterAlbedo = null; p.MeterFrame = null;
            return p;
        }

        /// <summary>(live10) This day with its sun at <paramref name="degrees"/> over the horizon (the showcase's finish: the steppe's low sun and long shadows).</summary>
        public EnvPlace SunAt(double degrees)
        {
            var p = (EnvPlace)MemberwiseClone();
            p.SunElevation = degrees;
            return p;
        }
    }

    /// <summary>wind.js PLACE_WIND, as placeWind gives it: the unit way (x, z) the wind blows, its speed (m/s) and gustiness (0..1).</summary>
    public sealed class EnvWind
    {
        public string Key;
        public double X, Z, Speed, Gust;
    }

    /// <summary>probe-lite.js PROBE_LITE_SKIES: one kind of sky (display colours).</summary>
    public sealed class ProbeSky
    {
        public string Name;
        public double[] Zenith, Horizon, Haze, SunColour, Ground;
        public bool GroundHaze;
    }

    /// <summary>probe-lite.js PROBE_LITE_HALLS: one hall's indoor light.</summary>
    public sealed class ProbeHall
    {
        public string Name;
        public double[] HallBase, Panel, Bounce;
        public double Probe, KeyGain;
    }

    public static class EnvLookup
    {
        public static EnvPlace Place(string key)
        {
            foreach (EnvPlace p in EnvTables.Places) if (p.Key == key) return p;
            return null;
        }

        public static EnvWeather Weather(string name)
        {
            foreach (EnvWeather w in EnvTables.Weathers) if (w.Name == name) return w;
            return null;
        }

        public static ProbeHall Hall(string name)
        {
            foreach (ProbeHall h in EnvTables.Halls) if (h.Name == name) return h;
            return null;
        }

        public static ProbeSky Sky(string name)
        {
            foreach (ProbeSky s in EnvTables.Skies) if (s.Name == name) return s;
            return null;
        }
    }
}
