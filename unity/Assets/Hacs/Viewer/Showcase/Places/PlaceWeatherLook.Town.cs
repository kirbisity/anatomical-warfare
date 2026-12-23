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
            Name = "wettown", Exposure = 0.9f, Contrast = 6f, Saturation = -10f, Dome = 0.95f, Haze = 0.35f, HazeLight = 1.05f, Meter = 0.2f, Aerial = 0.6f, AerialLight = 1.05f,
            SunGain = 1.1f, FillGain = 1.6f, FigureFill = 1.2f, Shafts = 0.4f,
            Bloom = 0.3f, BloomThreshold = 1f, BloomScatter = 0.7f, ShadowsCool = 0.08f, HighlightsWarm = 0.12f, Ao = 1.1f, AoRadius = 0.8f,
        };

        /// <summary>
        /// A lamplit town by night, no snow under it to carry the moon (FIRST VALUES): the blue hour's night with more moon and sky on the walls and the paving, its lanterns and its lit
        /// windows the light the fight is seen by.
        /// </summary>
        public static PlaceWeatherLook TownNight;   // (made in the table's own constructor, after BlueHour is)

        private static PlaceWeatherLook LampTown()
        {
            PlaceWeatherLook night = BlueHourBefore();
            night.Name = "townnight";
            night.Exposure = 1.7f; night.Contrast = 6f; night.SunGain = 1.8f; night.FillGain = 0.45f; night.FigureFill = 1.4f;
            night.Lamps = 3.5f; night.Glow = 2.4f; night.Torches = 2.4f;
            return night;
        }

        /// <summary>The places whose night is not the snow towns' blue hour.</summary>
        public static readonly System.Collections.Generic.Dictionary<string, PlaceWeatherLook> Nights = new System.Collections.Generic.Dictionary<string, PlaceWeatherLook>();

        /// <summary>The canal town's weathers (places/canaltown.js CT_AIR.own).</summary>
        public static readonly string[] WetTowns = { "canalmist", "canalshowers", "canalcloudy" };
    }
}
