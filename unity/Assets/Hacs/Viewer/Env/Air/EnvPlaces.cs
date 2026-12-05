using System;

namespace Hacs.Viewer.Env
{
    /// <summary>
    /// Which weather and which day a place has (src/env/index.js envWeatherOf, envPlaceDay, and wind.js placeWind for the open air), for the places the viewer draws: the rule the page follows
    /// for a recorded world. A pilot's world carries no level weather, so a place has its own weather (the field's and Sarhu's clear dusk, config.js); a level's fog [near, far] becomes the
    /// env's mist at the same thickness (<see cref="Mist"/>).
    /// </summary>
    public static class EnvPlaces
    {
        /// <summary>The place's description, or null where the open air has none (the ring: a hall).</summary>
        public static EnvPlace Place(string key) => key == null ? null : EnvLookup.Place(key);

        /// <summary>
        /// The place as it stands under a weather (index.js envPlaceDay): its own day for its own weather, a day of its own for a weather it names (`days`), and where its day is a mood
        /// (`other`) the other day under any weather but the one `than` names. A variant (`variants`, a level's) is laid over that.
        /// </summary>
        public static EnvPlace Day(EnvPlace own, EnvWeather weather, string variant = null)
        {
            EnvPlace day = DayOnly(own, weather);
            if (variant != null && own.Variants != null && own.Variants.TryGetValue(variant, out EnvPlace v)) return v;
            return day;
        }

        private static EnvPlace DayOnly(EnvPlace own, EnvWeather weather)
        {
            if (weather != null && own.Days != null && own.Days.TryGetValue(weather.Name, out EnvPlace day)) return day;
            if (own.Other == null || weather == null || weather.Name == own.OtherThan) return own;
            return own.Other;
        }

        /// <summary>A level's mist (scenarios.js `weather.fog` [near, far]) as the env draws it (index.js envWeatherOf): the visibility at which the haze is as thick midway, and the level's sun share if it says one.</summary>
        public static EnvWeather Mist(double fogNear, double fogFar, double? sun = null)
        {
            double midway = (fogNear + fogFar) / 2;
            return EnvLookup.Weather("mist").With(midway * EnvConfig.Air.Koschmieder / Math.Log(2), sun);
        }

        /// <summary>The wind a place has (wind.js placeWind with no level wind): ring's PLACE_WIND is calm.</summary>
        public static EnvWind WindOf(string key)
        {
            foreach (EnvWind w in EnvTables.Winds) if (w.Key == key) return w;
            foreach (EnvWind w in EnvTables.Winds) if (w.Key == "ring") return w;
            return null;
        }
    }
}
