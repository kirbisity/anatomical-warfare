namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>The wet town (12-22): the finish of the canal town's own weathers now it stands under the open air, shared by any paved town after rain.</summary>
    public sealed partial class PlaceWeatherLook
    {
        /// <summary>
        /// A paved town, damp or in showers. SECOND VALUES, after the first look in Unity (12-22: dark grey by day, the far bank lost), not judged since: an overcast forenoon, the far bank in thin mist, lime walls the lightest thing and dark tile under them,
        /// the colour quiet, the ground's own hue kept (granite, where <see cref="Own"/> browns a ploughed field).
        /// </summary>
        public static PlaceWeatherLook WetTown = new PlaceWeatherLook
        {
            // (final: seen in the player at 2560 against the page: the haze and the aerial perspective near halved (the far bank and the rows behind it read), the colour kept
            // (a card's mist greyed it to -53: no lower than -16), a thin mist lying on the canal)
            Name = "wettown", Exposure = 1.15f, Contrast = -10f, Saturation = 6f, SaturationLeast = 12f, Temperature = 10f, ContrastMost = 30f, MistFill = 2f, MistSun = 0.65f, OwnFogShare = 0.5f, HazeRed = 1.05f, HazeBlue = 0.95f, Dome = 0.95f, Haze = 0.2f, HazeLight = 1.05f, Meter = 0.2f, Aerial = 0.17f, AerialLight = 1.05f,
            Mist = 0.007f, MistHeight = 1.8f, MistFloor = -1.2f,
            SunGain = 1.1f, FillGain = 2.1f, FigureFill = 1.2f, Shafts = 0.4f,
            Bloom = 0.12f, BloomThreshold = 1f, BloomScatter = 0.7f, ShadowsCool = 0.14f, HighlightsWarm = 0.12f, Ao = 1.1f, AoRadius = 0.8f,
        };

        /// <summary>
        /// A lamplit town by night, no snow under it to carry the moon (FIRST VALUES): the blue hour's night with more moon and sky on the walls and the paving, its lanterns and its lit
        /// windows the light the fight is seen by.
        /// </summary>
        public static PlaceWeatherLook TownNight;   // (made in the table's own constructor, after BlueHour is)

        private static PlaceWeatherLook LampTown()
        {
            // (final, the canal town: on the blue hour as the Edo mansion's night measured it (amber under the clip, the neutral tone, the shade's blue muted), not the
            // values before it, which drew the town a flat navy wash with pale pink windows; a town has no snow to carry the moon, so more moon and sky on its lime walls)
            PlaceWeatherLook night = BlueHour.Copy();
            night.Name = "townnight";
            // (seen in the player at 2560: at the blue hour's exposure the town was a navy dark with pale windows; two stops up, the colour kept, the paper a deep amber,
            // the far haze at the night sky's own light, where the day's haze re-hued stood a pale band under the stars)
            night.Exposure = 2.4f; night.SunGain = 1f; night.FillGain = 0.6f; night.Saturation = 5f; night.Temperature = -6f; night.Tint = -20f; night.ShadeMute = 0.6f;
            night.Lamps = 4f; night.Glow = 1.6f; night.GlowWarm = 0.55f; night.Torches = 2f; night.Bloom = 1.2f; night.HighlightsWarm = 1f; night.NightHazeLight = 2.5f;
            return night;
        }

        /// <summary>The places whose night is not the snow towns' blue hour.</summary>
        public static readonly System.Collections.Generic.Dictionary<string, PlaceWeatherLook> Nights = new System.Collections.Generic.Dictionary<string, PlaceWeatherLook>();

        /// <summary>The canal town's weathers (places/canaltown.js CT_AIR.own).</summary>
        public static readonly string[] WetTowns = { "canalmist", "canalshowers", "canalcloudy" };
    }
}
