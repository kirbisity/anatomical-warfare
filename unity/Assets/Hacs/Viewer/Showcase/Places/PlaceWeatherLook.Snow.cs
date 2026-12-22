namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>The winter's day (12-22): the finish every snow weather of the day takes, shared as StormBreak and BlueHour are; a night under snow is the blue hour's.</summary>
    public sealed partial class PlaceWeatherLook
    {
        /// <summary>
        /// A snow day. FIRST VALUES, set from the owner's eight references (final/ref/pyongyang) by reading them and not yet judged in Unity: a low warm sun glowing through a
        /// cool haze, blue-grey shade, low saturation, the near things dark, the middle clear, the far land fading pale; the snow the brightest surface under a held-down dome.
        /// </summary>
        public static PlaceWeatherLook SnowDay = new PlaceWeatherLook
        {
            Name = "snowday", Exposure = 0f, Contrast = 14f, Saturation = -16f, Red = 1f, Blue = 1.02f, Dome = 0.75f, Meter = 0.4f,
            Haze = 0.9f, HazeLight = 0.95f, HazeRed = 0.97f, HazeBlue = 1.05f, Aerial = 0.8f, AerialLight = 0.95f, AerialSky = 0.5f, AerialSkyRise = 10f,
            SunGain = 1.35f, FillGain = 0.8f, HighlightsWarm = 0.35f, ShadowsCool = 0.22f, Bloom = 0.4f, BloomThreshold = 1f, BloomScatter = 0.75f,
            GroundNormal = 1.6f, Shafts = 1.3f, SunGlow = 2.5f, SunGlowTight = 300f, Ao = 1.1f, AoRadius = 0.8f, OwnBalance = true,
        };

        /// <summary>The weathers that take it: Pyongyang's own by day and the common snow and blizzard. (The open air's bare "snow" and "flurries" are left out: other places' cards stand under them as tuned.)</summary>
        public static readonly string[] SnowDays = { "siegesnow", "siegedawn", "siegemorning", "siegelate", "siegeovercast", "siegesnowhazy", "siegeclear", "siegemist", "snowday", "blizzard" };

        // (after every field's own value: the table is made)
        static PlaceWeatherLook() { foreach (string name in SnowDays) if (!Named.ContainsKey(name)) Named[name] = SnowDay; foreach (string name in WetTowns) if (!Named.ContainsKey(name)) Named[name] = WetTown; Picks["canaltown"] = "canalmist"; Nights["canaltown"] = TownNight = LampTown(); }

        /// <summary>A copy of its own, to change.</summary>
        public PlaceWeatherLook Copy() => (PlaceWeatherLook)MemberwiseClone();
    }
}
