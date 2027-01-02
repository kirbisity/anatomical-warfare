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
            SunGain = 1.35f, FillGain = 0.8f, HighlightsWarm = 0.35f, WarmUnveiled = 0.4f, ShadowsCool = 0.22f, Bloom = 0.4f, BloomThreshold = 1f, BloomScatter = 0.75f,
            GroundNormal = 1.6f, Shafts = 1.3f, SunGlow = 2.5f, SunGlowTight = 300f, Ao = 1.1f, AoRadius = 0.8f, OwnBalance = true,
        };

        /// <summary>
        /// (final) Pyongyang's own day, under its own weathers (the siege's): the snow day's, tuned at the town against the eight snow references. The common snow day
        /// (<see cref="SnowDay"/>) is left as it was for the places that stand under it.
        /// </summary>
        public static PlaceWeatherLook SiegeDay = new PlaceWeatherLook
        {
            Name = "siegeday", Exposure = -0.5f, Contrast = -36f, Saturation = -18f, Red = 1.02f, Blue = 0.98f, Dome = 1.0f, Meter = 0.4f,
            Haze = 1.5f, HazeLight = 0.9f, HazeRed = 1.05f, HazeBlue = 0.96f, Aerial = 1.1f, AerialLight = 0.9f, AerialSky = 0.15f, AerialSkyRise = 10f,
            // (pass 3, by measure against the eight snow references (mean luma 135, 5th percentile 46, median 129, 95th 236, the shade a faint warm grey): the
            // contrast taken down, the shade lifted and its blue taken out; black is left to the eaves and the gates)
            SunGain = 1.15f, FillGain = 2.4f, HighlightsWarm = 1.0f, WarmUnveiled = 0.3f, ShadowsCool = 0f, Bloom = 0.4f, BloomThreshold = 1f, BloomScatter = 0.75f,
            // (12-24, seen at a man's height: at 1.0 and the scan's own tile the trodden scan's creases drew as dark cracks in frozen mud; flatter and at half the tile it is snow)
            GroundNormal = 0.14f, GroundTile = 0.5f, Shafts = 1.3f, SunGlow = 5.5f, SunGlowTight = 120f, Ao = 1.1f, AoRadius = 0.8f, OwnBalance = true,
        };
        /// <summary>
        /// (12-24) Pyongyang's late afternoon, the weather a player picks as "Late afternoon, low sun" (siegelate): the sun ten degrees up in the west through thin
        /// cloud, full on the wall's outer face and the gate. The siege day's, with the shape the low sun gives put back: the lit side warm, the shade blue and left
        /// deeper, the snow's grain raked, the white held under the clip. FIRST VALUES, to be judged in Unity.
        /// </summary>
        public static PlaceWeatherLook SiegeLate = new PlaceWeatherLook
        {
            Name = "siegelate", Exposure = -1.25f, Contrast = -14f, Saturation = -4f, Red = 1f, Blue = 1f, Dome = 1.0f, Meter = 0.4f,
            Haze = 1.5f, HazeLight = 0.9f, HazeRed = 1f, HazeBlue = 1f, Aerial = 1.1f, AerialLight = 0.9f, AerialSky = 0.15f, AerialSkyRise = 10f,
            SunGain = 1.4f, FillGain = 2.0f, HighlightsWarm = 0.8f, WarmUnveiled = 0.45f, ShadowsCool = 0.15f, Bloom = 0.4f, BloomThreshold = 1f, BloomScatter = 0.75f,
            GroundNormal = 0.14f, GroundTile = 0.5f, Shafts = 1.5f, SunGlow = 5.5f, SunGlowTight = 120f, Ao = 1.2f, AoRadius = 0.8f, OwnBalance = true,
        };
        public static readonly string[] SiegeDays = { "siegesnow", "siegedawn", "siegemorning", "siegelate", "siegeovercast", "siegesnowhazy", "siegeclear", "siegemist" };


        /// <summary>
        /// (final) The siege's night: Pyongyang's, the blue hour taken down to black and warm. The far mountains dark under the sky (the haze at the night horizon's own
        /// light), the snow's blue taken out so the dark is black and not navy, the lanterns, the lit paper and the fires the colour in the frame.
        /// </summary>
        public static PlaceWeatherLook SiegeNight;   // (made in the static constructor, after the blue hour it copies)

        /// <summary>
        /// A night of heavy snow, anywhere: the siege's night under a closed sky. Cloud and snow pass the light between them, so it is lighter than a clear night and has no hard moon: the sky's
        /// fill a stop up and grey-blue, and the men away from the torches keep the red and the green of their coats.
        /// </summary>
        public static PlaceWeatherLook SnowfallNight;   // (made in the static constructor, after the siege's night it copies)

        private static PlaceWeatherLook Snowfall()
        {
            PlaceWeatherLook night = SiegeNight.Copy();
            night.Name = "snowfallnight";
            night.FillGain *= 2f; night.FigureFill = 2.2f; night.NightZenith = 0x0d1118; night.NightHorizon = 0x232833;
            return night;
        }

        private static PlaceWeatherLook Siege()
        {
            PlaceWeatherLook night = BlueHourBefore();
            night.Name = "siegenight";
            // (12-25: the day's ground under the night's lights. Left at the scans' own, the untrodden snow's wind ripples stood seven times the day's (1.0 against 0.14)
            // and at twice its size: a coal bed's or a lantern's light grazing the yard drew it in stripes, a zebra. A little over the day's, for a low small light)
            night.GroundNormal = 0.2f; night.GroundTile = 0.5f;
            night.NightHazeLight = 3f; night.Exposure = 1.9f; night.Saturation = -45f; night.Lamps = 2.8f; night.Glow = 1.7f; night.Torches = 3.0f; night.TorchReach = 4.5f; night.SunGain = 1.3f; night.Saturation = -22f; night.HighlightsWarm = 1.2f;   // (close-out: at 4.5 the pool burnt the snow and the men beside it white) night.HighlightsWarm = 0.5f;
            return night;
        }

        /// <summary>The weathers that take it: Pyongyang's own by day and the common snow and blizzard. (The open air's bare "snow" and "flurries" are left out: other places' cards stand under them as tuned.)</summary>
        public static readonly string[] SnowDays = { "siegesnow", "siegedawn", "siegemorning", "siegelate", "siegeovercast", "siegesnowhazy", "siegeclear", "siegemist", "snowday", "heavysnow", "blizzard" };

        // (after every field's own value: the table is made)
        static PlaceWeatherLook() { Named["rainstorm"] = Storm; foreach (string name in SiegeDays) Named[name] = SiegeDay; Named["siegelate"] = SiegeLate; foreach (string name in SnowDays) if (!Named.ContainsKey(name)) Named[name] = SnowDay; foreach (string name in WetTowns) if (!Named.ContainsKey(name)) Named[name] = WetTown; Picks["canaltown"] = "canalmist"; Named["canaltown:canalmist"] = Named["canaltown:mist"] = CanalDawn = MorningOnTheCanal(); Named["canaltown:rainstorm"] = TownStorm = StormOverTheTown(); Nights["canaltown"] = TownNight = LampTown(); Nights["pyongyang"] = Nights["pyongyangtown"] = SiegeNight = Siege(); SnowfallNight = Snowfall(); Named["coast"] = Named["fair"] = Coast; Named["sarhu:mist"] = Named["byeokjegwan:mist"] = FieldMist = MistOverFields(); Named["stormbreak"] = SeaStorm = StormAtSea(); CoastNight = HarbourNight(); foreach (string key in Coasts) { Picks[key] = "coast"; Nights[key] = CoastNight; } Named["afterrain"] = AfterRain = MorningAfterRain(); MoonField = MoonOverField(); foreach (string key in WetMornings) { Picks[key] = "afterrain"; Nights[key] = MoonField; } }

        /// <summary>A copy of its own, to change.</summary>
        public PlaceWeatherLook Copy() => (PlaceWeatherLook)MemberwiseClone();
    }
}
