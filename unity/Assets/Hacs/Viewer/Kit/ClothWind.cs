using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>A level's weather as wind.js placeWind reads it: its own wind (any of speed, gust, toward given), or fog.</summary>
    public struct WeatherWind
    {
        public bool HasWind, Fog;
        /// <summary>weather.wind.speed / gust, NaN when the weather does not say (the place's own is kept).</summary>
        public double Speed, Gust;
        /// <summary>weather.wind.toward (x, z), or null.</summary>
        public double[] Toward;

        public static WeatherWind None => new WeatherWind { Speed = double.NaN, Gust = double.NaN };
        public static WeatherWind Foggy => new WeatherWind { Fog = true, Speed = double.NaN, Gust = double.NaN };
        public static WeatherWind Wind(double speed, double gust, double[] toward = null) => new WeatherWind { HasWind = true, Speed = speed, Gust = gust, Toward = toward };
    }

    /// <summary>wind.js placeWind's answer: the unit way (x, z), the mean speed (m/s) and how gusty (0..1).</summary>
    public struct PlaceWindBase
    {
        public double X, Z, Speed, Gust;
    }

    /// <summary>
    /// src/wind.js (PLACE_WIND, placeWind, windNow) and src/clothwind.js updateClothWind, ported (slice G4-W3): the air the cloth and mail swing in.
    /// Left out: wind.js's `windOver` (the open air's weather: env/index.js, not yet ported), the Dunnottar look's wind (stagelooks.js), and the
    /// `swell` gust field of its own, and the flame's tilt and axis (they belong to the fire's slice).
    /// </summary>
    public static class ClothWind
    {
        // WIND (wind.js :19-40)
        public const double MistMost = 0.8, Turn = 0.45, Swing = 1.0;
        private static readonly double[] GustRates = { 0.063, 0.151, 0.37, 0.93 };
        private static readonly double[] GustWeights = { 0.45, 0.3, 0.17, 0.08 };
        private static readonly double[] TurnRates = { 0.047, 0.113, 0.29 };

        // CLOTH_WIND (clothwind.js :13-25); the flap's frequency per m/s and the gusts' length are the cloth shader's (Hacs/Armour's sway)
        public const double FullAt = 9;
        public const double FlutterHz = 0.3, GustLength = 9;

        private struct Own
        {
            public double X, Z, Speed, Gust;
            public Own(double x, double z, double speed, double gust) { X = x; Z = z; Speed = speed; Gust = gust; }
        }

        // PLACE_WIND (wind.js :47-88), in the source's order; `ring` is what an unknown place gets.
        private static readonly string[] PlaceNames =
        {
            "ring", "stadium", "subway", "colosseum", "meadow", "town", "port", "sengoku", "plain", "field", "coastFort", "coastVillage", "hospitallerFort",
            "jiangnan", "canaltown", "pyongyang", "pyongyangtown", "cajamarca", "edoMansion", "mobei", "catalaunian", "sarhu", "carrhae", "agincourt",
            "lastgate", "cerignola", "pearlRiver", "stage", "dunnottar",
        };

        private static readonly Own[] Places =
        {
            new Own(1, 0, 0, 0), new Own(1, 0, 0, 0), new Own(1, 0, 0.3, 0.6), new Own(0.94, 0.34, 2, 0.35), new Own(0.94, 0.34, 2.5, 0.4), new Own(0.8, 0.6, 1.5, 0.35),
            new Own(0.6, -0.25, 4, 0.4), new Own(0.94, 0.34, 2, 0.35), new Own(0.94, -0.34, 3, 0.35), new Own(0.94, 0.34, 7, 0.55), new Own(0.3, -0.95, 4.5, 0.3),
            new Own(0.3, -0.95, 4.5, 0.3), new Own(0.4, 0.92, 3, 0.25), new Own(0.94, 0.34, 1.2, 0.3), new Own(0.99, 0.15, 1.4, 0.3), new Own(0.8, 0.6, 4, 0.5),
            new Own(0.8, 0.6, 4, 0.5), new Own(-0.8, 0.6, 2.5, 0.35), new Own(0.8, 0.6, 0.8, 0.2), new Own(0.94, 0.34, 6, 0.45), new Own(0.94, 0.34, 2, 0.3),
            new Own(0.94, 0.34, 4, 0.4), new Own(0.8, -0.6, 3, 0.4), new Own(0.94, 0.34, 3, 0.35), new Own(0.94, 0.34, 1, 0.3), new Own(0.94, 0.34, 2, 0.3),
            new Own(0.8, 0.6, 1.6, 0.3), new Own(0.94, 0.34, 3, 0.3), new Own(3.2, -1.4, 6, 0.4),
        };

        /// <summary>PLACE_WIND's keys, in the source's order.</summary>
        public static IReadOnlyList<string> PlaceKeys => PlaceNames;

        /// <summary>wind.js placeWind(place, weather): the place's air, the weather's over it (a level's own wind; fog without one lies near calm).</summary>
        public static PlaceWindBase PlaceWind(string place, WeatherWind weather)
        {
            Own own = Places[0];
            for (int i = 0; i < PlaceNames.Length; i++) if (PlaceNames[i] == place) { own = Places[i]; break; }
            double speed = own.Speed, gust = own.Gust;
            if (weather.HasWind)
            {
                speed = double.IsNaN(weather.Speed) ? speed : weather.Speed;
                gust = double.IsNaN(weather.Gust) ? gust : weather.Gust;
            }
            else if (weather.Fog) speed = Math.Min(speed, MistMost);
            double tx = own.X, tz = own.Z;
            if (weather.HasWind && weather.Toward != null) { tx = weather.Toward[0]; tz = weather.Toward[1]; }
            double length = JsMath.Hypot(tx, tz);
            if (length == 0 || double.IsNaN(length)) length = 1;
            return new PlaceWindBase { X = tx / length, Z = tz / length, Speed = speed, Gust = gust };
        }

        private static double Sines(double[] rates, double[] weights, double time, double seed)
        {
            double sum = 0, total = 0;
            for (int index = 0; index < rates.Length; index++)
            {
                double weight = weights != null ? weights[index] : 1;
                sum += weight * JsMath.Sin(Math.PI * 2 * rates[index] * time + seed * (index * 2.31 + 1.7));
                total += weight;
            }
            return sum / total;
        }

        /// <summary>wind.js windNow(base, time): the wind outside now, gusting over the fight's time (m/s along x and z, and its speed).</summary>
        public static void WindNow(in PlaceWindBase wind, double time, out double x, out double z, out double speed)
        {
            double swell = JsMath.Exp(Swing * wind.Gust * Sines(GustRates, GustWeights, time, 1));
            speed = wind.Speed * swell;
            double turn = wind.Gust * Turn * Sines(TurnRates, null, time, 2);
            double cos = JsMath.Cos(turn), sin = JsMath.Sin(turn);
            x = (wind.X * cos - wind.Z * sin) * speed;
            z = (wind.X * sin + wind.Z * cos) * speed;
        }

        // ---- the shared uniforms (clothwind.js updateClothWind)

        /// <summary>uWindStrength: 0..1 of <see cref="FullAt"/>.</summary>
        public static double Strength;
        /// <summary>uWindWay: the unit way (x, z); kept from the last frame the wind was above 1e-3 m/s.</summary>
        public static double WayX = 1, WayZ;
        /// <summary>uWindTime: the fight's time (s).</summary>
        public static double Time;
        /// <summary>AIR_NOW: the air now (m/s along x and z, its speed) and the time, for what moves on the CPU in it.</summary>
        public static double AirX, AirZ, AirSpeed, AirTime;

        /// <summary>clothwind.js updateClothWind for a view of `place` (and `weather`) at the fight's `time`: sets the shared uniforms. `cache` carries the place's base between frames (the page's view.clothWindBase).</summary>
        public static void Update(ref PlaceWindBase cache, ref string cachedPlace, string place, WeatherWind weather, double time)
        {
            if (cachedPlace == null || cachedPlace != place)
            {
                cache = PlaceWind(place, weather);
                cachedPlace = place;
            }
            WindNow(cache, time, out double x, out double z, out double speed);
            if (speed > 1e-3) { WayX = x / speed; WayZ = z / speed; }
            Strength = Math.Min(1, speed / FullAt);
            Time = time;
            AirX = x; AirZ = z; AirSpeed = speed; AirTime = time;
        }
    }
}
