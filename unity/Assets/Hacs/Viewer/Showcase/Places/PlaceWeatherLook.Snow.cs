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
            Name = "snowday", Exposure = -0.55f, Contrast = 4f, Saturation = -16f, Red = 1f, Blue = 1.02f, Dome = 0.85f, Meter = 0.4f,
            Haze = 1.5f, HazeLight = 0.78f, HazeRed = 0.97f, HazeBlue = 1.05f, Aerial = 1.1f, AerialLight = 0.78f, AerialSky = 0.15f, AerialSkyRise = 10f,
            SunGain = 0.95f, FillGain = 2.4f, HighlightsWarm = 0.7f, ShadowsCool = 0.2f, Bloom = 0.4f, BloomThreshold = 1f, BloomScatter = 0.75f,
            GroundNormal = 1.6f, Shafts = 1.3f, SunGlow = 3.5f, SunGlowTight = 300f, Ao = 1.1f, AoRadius = 0.8f, OwnBalance = true,
        };

        /// <summary>
        /// (final) The siege's night: Pyongyang's, the blue hour taken down to black and warm. The far mountains dark under the sky (the haze at the night horizon's own
        /// light), the snow's blue taken out so the dark is black and not navy, the lanterns, the lit paper and the fires the colour in the frame.
        /// </summary>
        public static PlaceWeatherLook SiegeNight;   // (made in the static constructor, after the blue hour it copies)

        private static PlaceWeatherLook Siege()
        {
            PlaceWeatherLook night = BlueHour.Copy();
            night.Name = "siegenight";
            night.NightHazeLight = 3f; night.Exposure = 1.9f; night.Saturation = -45f; night.Lamps = 2.8f; night.Glow = 1.7f; night.Torches = 3.2f; night.SunGain = 1.6f; night.HighlightsWarm = 0.5f;
            return night;
        }

        /// <summary>The weathers that take it: Pyongyang's own by day and the common snow and blizzard. (The open air's bare "snow" and "flurries" are left out: other places' cards stand under them as tuned.)</summary>
        public static readonly string[] SnowDays = { "siegesnow", "siegedawn", "siegemorning", "siegelate", "siegeovercast", "siegesnowhazy", "siegeclear", "siegemist", "snowday", "blizzard" };

        // (after every field's own value: the table is made)
        static PlaceWeatherLook() { foreach (string name in SnowDays) if (!Named.ContainsKey(name)) Named[name] = SnowDay; foreach (string name in WetTowns) if (!Named.ContainsKey(name)) Named[name] = WetTown; Picks["canaltown"] = "canalmist"; Nights["canaltown"] = TownNight = LampTown(); Nights["pyongyang"] = Nights["pyongyangtown"] = SiegeNight = Siege(); }

        /// <summary>A copy of its own, to change.</summary>
        public PlaceWeatherLook Copy() => (PlaceWeatherLook)MemberwiseClone();
    }
}
