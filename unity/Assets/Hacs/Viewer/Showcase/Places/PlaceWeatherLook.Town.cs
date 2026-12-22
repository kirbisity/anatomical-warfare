namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>The wet town (12-22): the finish of the canal town's own weathers now it stands under the open air, shared by any paved town after rain.</summary>
    public sealed partial class PlaceWeatherLook
    {
        /// <summary>
        /// A paved town, damp or in showers. FIRST VALUES, not judged in Unity: a soft grey day, the far bank in thin mist, lime walls the lightest thing and dark tile under them,
        /// the colour quiet, the ground's own hue kept (granite, where <see cref="Own"/> browns a ploughed field).
        /// </summary>
        public static PlaceWeatherLook WetTown = new PlaceWeatherLook
        {
            Name = "wettown", Contrast = 12f, Saturation = -12f, Dome = 0.6f, Haze = 1f, HazeLight = 0.85f, Meter = 0.3f, Aerial = 1f, AerialLight = 0.85f,
            Bloom = 0.3f, BloomThreshold = 1f, BloomScatter = 0.7f, ShadowsCool = 0.08f, HighlightsWarm = 0.12f, Ao = 1.1f, AoRadius = 0.8f,
        };

        /// <summary>The canal town's weathers (places/canaltown.js CT_AIR.own).</summary>
        public static readonly string[] WetTowns = { "canalmist", "canalshowers", "canalcloudy" };
    }
}
