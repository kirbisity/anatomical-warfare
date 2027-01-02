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
        /// (final, round 4) The canal town's own day (its weather "canalmist" there: <see cref="Named"/> "canaltown:canalmist"): a low sun through the morning mist
        /// over the water, warm on the lime walls, the gables' long shadows blue across the wet flags, the far bank pale in the mist. After the dawn picture of
        /// the stone bridge (mean 140, p5 62, p50 138, p95 229; the shade cool and near grey). FIRST VALUES, written unseen. The overcast forenoon stays the
        /// wet town's, under "canalcloudy" and "canalshowers" and at every other place.
        /// </summary>
        public static PlaceWeatherLook CanalDawn;

        private static PlaceWeatherLook MorningOnTheCanal()
        {
            PlaceWeatherLook dawn = WetTown.Copy();
            dawn.Name = "canaldawn";
            // (the light: the sun 15 degrees up and several times the overcast's, the sky's fill down so the shade is a shade; turned to rake the square from over the canal)
            dawn.SunHeight = 21f; dawn.SunTurn = 62f; dawn.SunGain = 6f; dawn.FillGain = 1.8f; dawn.FigureFill = 1.3f;
            dawn.Exposure = 1.2f; dawn.Contrast = 6f; dawn.Saturation = 8f; dawn.Temperature = 12f; dawn.ShadowsCool = 0.08f; dawn.HighlightsWarm = 0.3f;
            // (the air: the mist thicker and deeper on the water and lit warm toward the sun, the shafts through the gaps between the roofs)
            // (round 5, the owner's reader: one pale haze lay over everything. Mist in depth: the fog on the near things down (Haze), the air's own perspective up so the
            // far row and the gables fade (Aerial, thinning with height), and the mist on the water thicker and lower, a bright warm band over the canal (Mist at the
            // water's level, thinning over a man's height and a half). FIRST VALUES, to tune live)
            dawn.Haze = 0.16f; dawn.HazeLight = 1.1f; dawn.HazeRed = 1.12f; dawn.HazeBlue = 0.92f; dawn.Aerial = 0.34f; dawn.AerialLight = 1.2f; dawn.Mist = 0.03f; dawn.MistHeight = 1.5f; dawn.MistSun = 1f; dawn.Shafts = 0.9f; dawn.Bloom = 0.22f;
            // (the sky: a photographed clear one behind the mist in place of the deck's repeating cloud: Poly Haven's kloofendal_43d_clear_puresky, CC0, in the project
            // already as the Colosseum's; its sun at 0.600 across and 43 degrees up, turned and lowered onto ours; pale to a third of the way up)
            // (round 5, the reader: by day the sky and the far end were one cream sheet. The broken-cloud sky (the wet town's dry days' map), more of its own blue, the haze whole only low down. NOT YET SEEN)
            dawn.SkyMapPath = "Assets/ThirdParty/PolyHaven/kloofendal_48d_partly_cloudy_puresky/kloofendal_48d_partly_cloudy_puresky_4k.hdr"; dawn.SkyMapSunU = 0.595f; dawn.SkyMapSunEl = 48f; dawn.SkyMapShare = 1f;
            dawn.SkyMapGain = 1.3f; dawn.SkyMapSaturation = 0.5f; dawn.SkyMapHaze = 0.45f; dawn.SkyMapHazeRise = 0.3f; dawn.SkyMapGlow = 0.5f;
            return dawn;
        }

        /// <summary>
        /// (1-2) The shared storm in the canal town: its deck, its veil and its light as they are everywhere (<see cref="Storm"/>). The town's own: half a stop down, for its walls
        /// hide half the sky from the probe and the lens opened for it; the lanterns and the lit paper hung out under the black sky, amber, and the flags under a film of
        /// water that mirrors them. FIRST VALUES, UNSEEN (the lamps' and the paper's are before <see cref="PlaceHours.Lamped"/>, which leaves a storm by day 0.36 of them).
        /// </summary>
        public static PlaceWeatherLook TownStorm;

        private static PlaceWeatherLook StormOverTheTown()
        {
            PlaceWeatherLook storm = Storm.Copy();
            storm.Name = "townstorm";
            storm.Exposure -= 0.55f; storm.Lamps = 4.2f; storm.Glow = 2.6f; storm.GlowWarm = 0.6f; storm.HighlightsWarm = 0.25f; storm.PavedSheen = 0.72f;
            return storm;
        }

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

        /// <summary>
        /// (final, the coastal fort) A fair day by the sea: a clear blue sky with small clouds, a high sun on pale stone, cool shade, the far shore in a thin blue haze. The coasts'
        /// own day (they had no finish: the stand-in family's look drew them a cream wash, sea and sand white) and the weather "fair" anywhere. Judged against the owner's six
        /// pictures (the sunny fort over its rocks, the fort across the water, the rampart over the fields).
        /// </summary>
        public static PlaceWeatherLook Coast = new PlaceWeatherLook
        {
            Name = "coast", Exposure = 0.1f, Contrast = -12f, Saturation = 0f, Temperature = -12f, Red = 0.92f, Blue = 1.04f, HazeRed = 0.85f, HazeBlue = 1.15f, Dome = 1f, Haze = 0.6f, HazeLight = 1f, Meter = 0.3f, Aerial = 0.6f, AerialLight = 0.9f,
            SunGain = 1.2f, FillGain = 1.1f, FigureFill = 1.2f, SunHeight = 34f, CloudGain = 2f,
            CloudSize = 800f, CloudLit = 0.82f, CloudShade = 0.6f, CloudSoft = 0.25f, CloudDrift = 2f,
            Bloom = 0.15f, BloomThreshold = 1f, BloomScatter = 0.7f, ShadowsCool = -0.06f,   // (pass 3: 0.15 cooled the shade: the wall out of the sun read grey beside the picture's cream; a little warm)
            HighlightsWarm = 0f, Ao = 1.1f, AoRadius = 0.8f,
            // (pass 2, unseen: the deck drew no clouds on the fair day and a flat pale dome. A photographed sky of small cumulus (Poly Haven's
            // kloofendal_48d_partly_cloudy_puresky, CC0: its sun at 0.595 across and 48 degrees up, turned onto ours), the haze whole at the horizon only)
            SkyMapPath = "Assets/ThirdParty/PolyHaven/kloofendal_48d_partly_cloudy_puresky/kloofendal_48d_partly_cloudy_puresky_4k.hdr", SkyMapSunU = 0.595f, SkyMapSunEl = 48f, SkyMapShare = 1f,
            // (pass 3: the zenith stood cobalt: the scan's blue eased, its contrast its own)
            SkyMapGain = 1f, SkyMapContrast = 1f, SkyMapPivot = 0.5f, SkyMapMost = 4f, SkyMapSaturation = 0.82f, SkyMapHaze = 0.1f, SkyMapHazeRise = 0.08f,
        };

        /// <summary>
        /// (final, the coastal fort) The storm breaking, asked for by name over any place (-hacsWeather stormbreak): the meadow's <see cref="StormBreak"/>, made after it,
        /// so a sea's or a town's tuning of it leaves the meadow's own day as it was judged.
        /// </summary>
        public static PlaceWeatherLook SeaStorm;

        private static PlaceWeatherLook StormAtSea()
        {
            PlaceWeatherLook storm = StormBreak.Copy();
            storm.Name = "seastorm";
            // (pale sand and limestone under the meadow's storm sun (gain 4.6 on dark grass) stood a blown yellow, the sea a bright cyan: the sun's gold a third, the
            // frame a stop and a half down and greyer)
            storm.Exposure = -0.2f; storm.SunGain = 1.8f; storm.Saturation = -30f; storm.Contrast = 30f; storm.GroundRed = 1.05f; storm.GroundBlue = 0.92f; storm.HighlightsWarm = 0.25f; storm.Dome = 0.45f;
            // (the low sun behind the fort and the town from the besiegers' side, the pictures' town dark against the break and its road on the water; the meadow's own turn is its Tune's)
            storm.SunTurn = 180f;
            // (pass 2, unseen: the land in the storm's shade stood near black and the men with it: the sky's fill and the figures' own up, the frame a little)
            storm.Exposure = -0.1f; storm.FillGain *= 1.35f; storm.FigureFill *= 1.2f;
            return storm;
        }

        /// <summary>(final, the coastal fort) A harbour by night: the lamplit town's, made after it.</summary>
        public static PlaceWeatherLook CoastNight;

        private static PlaceWeatherLook HarbourNight()
        {
            PlaceWeatherLook night = TownNight.Copy();
            night.Name = "coastnight";
            // (pale limestone and sand under the town's torches clipped white, the helmets blazing: the torches and their glow down)
            night.Torches = 0.5f; night.Glow = 0.8f; night.Bloom = 0.3f;   // (pass 3: 0.7, 0.4: the helmets' highlights still hot)
            // (pass 2, seen: at the town's exposure the limestone stood day-grey under the stars and pale cloth clipped; a stop down, the moon's fill with it)
            night.Exposure = 1.4f; night.FillGain = 0.5f;
            return night;
        }

        /// <summary>(final) The coasts under the open air, which pick <see cref="Coast"/> for their own day.</summary>
        public static readonly string[] Coasts = { "hospitallerFort", "coastFort", "coastVillage" };

        /// <summary>
        /// (final, all scenes; FIRST VALUES) A mist over open fields (Byeokjegwan, 27 January 1593: a thaw's mud under a low grey morning). The place had no finish under
        /// its card's mist and stood as the field's own look tuned by the card: contrast 49 and saturation -43 over a mist, the frame near black, Li Rusong's plum a black.
        /// A mist is the lowest contrast there is: the wet town's overcast (seen and judged) without its lying canal mist.
        /// </summary>
        public static PlaceWeatherLook FieldMist;

        private static PlaceWeatherLook MistOverFields()
        {
            PlaceWeatherLook mist = WetTown.Copy();
            mist.Name = "fieldmist";
            // (seen in the player: the wet town's exposure is over its own darker base and burnt the field white: none here; the plum, the green and the blue of the Ming read)
            mist.Exposure = 0f; mist.FillGain = 1.8f; mist.Mist = 0f; mist.Temperature = 0f; mist.Saturation = 14f; mist.SaturationLeast = -25f; mist.Contrast = -22f; mist.ContrastMost = 24f; mist.HazeRed = 1f; mist.HazeBlue = 1f; mist.FigureFill = 1.4f;
            return mist;
        }

        /// <summary>The places whose night is not the snow towns' blue hour.</summary>
        public static readonly System.Collections.Generic.Dictionary<string, PlaceWeatherLook> Nights = new System.Collections.Generic.Dictionary<string, PlaceWeatherLook>();

        /// <summary>The canal town's weathers (places/canaltown.js CT_AIR.own).</summary>
        public static readonly string[] WetTowns = { "canalmist", "canalshowers", "canalcloudy" };
    }
}
