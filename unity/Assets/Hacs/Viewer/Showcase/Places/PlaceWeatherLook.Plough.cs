namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>The morning after rain (the meadow's variants: Agincourt): the storm break's weather thinned to a bright broken deck over wet ground.</summary>
    public sealed partial class PlaceWeatherLook
    {
        /// <summary>
        /// The morning after a night of rain, asked for by name over any place (-hacsWeather afterrain) and Agincourt's own day (25 October 1415: overcast, wet and cold, but
        /// light): the meadow's <see cref="StormBreak"/>, made after it, so the meadow's own day stays as it was judged. Its deck bright and broken, not a dark storm's; a
        /// pale low sun through it in soft pools, the shade under the cloud cool and readable, the far land in a light grey haze. The ground keeps its own colour (wet clay,
        /// where the storm warms a sward toward yellow-green) and no flowers stand.
        /// FIRST VALUES, written without Unity and not yet judged in a still: under <see cref="Own"/> Agincourt drew near black (in force: exposure -0.45, contrast 75,
        /// saturation -55, a sun of 0.22 under a fill of 1).
        /// </summary>
        public static PlaceWeatherLook AfterRain;

        private static PlaceWeatherLook MorningAfterRain()
        {
            PlaceWeatherLook wet = StormBreak.Copy();
            wet.Name = "afterrain";
            // (the frame: a stop over the own finish's, the place's own hard grade (contrast 1.38, saturation 0.82) eased so the shade is not crushed, a cool cast)
            wet.Exposure = 1.1f; wet.Contrast = -15f; wet.Saturation = -10f; wet.Red = 0.97f; wet.Blue = 1.04f;
            // (the sky: the photographed deck paler and flatter (a bright overcast with gaps, not slate with one break), greyer; the dome's light up with it)
            wet.Dome = 0.55f; wet.SkyMapGain = 1f; wet.SkyMapContrast = 1.15f; wet.SkyMapSaturation = 0.6f;
            // (the light: Agincourt's page sun is a full overcast's (0.06 of a clear day's, 0.22 here beside a fill of 1): a pale sun that still throws a soft shadow
            // is about twice the fill; under a cloud more than half of it is left, the pools' edges wide and soft; the fill whole, so shade reads)
            wet.SunGain = 10f; wet.FillGain = 1f; wet.FigureFill = 1.5f;
            wet.CloudSize = 1400f; wet.CloudLit = 0.45f; wet.CloudShade = 0.55f; wet.CloudSoft = 0.35f; wet.CloudBroad = 0.5f;
            wet.Shafts = 0f; wet.Beams = 0f;
            // (the air: more of it and lighter, the woods' ends and the far village grey in it)
            wet.Haze = 1.6f; wet.HazeLight = 0.7f; wet.Aerial = 1.1f; wet.AerialLight = 0.85f;
            // (the ground its own: no storm gold on the clay, the stubble left straw, no flowers in October)
            wet.GroundRed = 1f; wet.GroundBlue = 1f; wet.DryGreen = 0f; wet.SoilWarm = 0f; wet.Flowers = 0f; wet.BladeGrey = 0.85f; wet.LowLeafGain = 0.35f;
            wet.HighlightsWarm = 0.15f; wet.ShadowsCool = 0.2f; wet.ShadeMute = 0.2f; wet.Bloom = 0.2f;
            return wet;
        }

        /// <summary>
        /// An open field's night with no snow and no lamps to carry it (Agincourt): the moon alone. The blue hour's, whose steel and wet mud went black with the sky: the moon stronger, so it lies
        /// along the wet furrows and on the men's tops, a cool edge of it on helmets and shoulders (<see cref="RimSteel"/>), and no more light from the sky than before: the shade stays black.
        /// </summary>
        public static PlaceWeatherLook MoonField;   // (made in the table's own constructor, after BlueHour is)

        private static PlaceWeatherLook MoonOverField()
        {
            PlaceWeatherLook night = BlueHour.Copy();
            night.Name = "moonfield";
            // (seen live at Agincourt: at the blue hour's values the harnesses and the mud were one black; a stop and three quarters up by the moon, the helmets, the wet furrows and the shirts
            // read and the wood's foot stays black; less colour, as an eye by the moon has; the far haze the night's own, where the day's re-hued lay a blue-white band under the sky)
            night.Exposure = 1.9f; night.SunGain = 4f; night.RimSteel = 1.2f; night.Saturation = -32f; night.NightHazeLight = 3f;
            return night;
        }

        /// <summary>The places whose own day is the morning after rain (<see cref="Picks"/>).</summary>
        public static readonly string[] WetMornings = { "agincourt" };
    }
}
