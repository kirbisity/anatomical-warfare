using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (next18) The showcase's finish of a weather of the one weather system (WeatherPresets: a place picks a weather, it builds none of its own): what Unity draws over
    /// the open air's sky, cloud and haze for it, shared by every place under that weather, each place tuning only its colour and light (<see cref="Tune"/>). The grade
    /// (stops, contrast and saturation in URP's units added, the filter's red and blue scaled), the dome's light, the land's haze (a share of the page's for the place's
    /// visibility, in the page's horizon colour times <see cref="HazeLight"/>), the meter's turn toward the sun, the clouds' shadows on the land (the sun's cookie: a
    /// tile <see cref="CloudSize"/> m across, <see cref="CloudLit"/> of it in sun, <see cref="CloudShade"/> of the sun left under the cloud, drifting at
    /// <see cref="CloudDrift"/> m/s) and the shafts the volumetric march draws through the gaps (<see cref="Shafts"/>: the march's air thickened by it). Pure (no UnityEngine).
    /// </summary>
    public sealed class PlaceWeatherLook
    {
        public string Name;
        /// <summary>Stops, contrast and saturation added to the grade (URP's units).</summary>
        public float Exposure, Contrast, Saturation;
        public float Red = 1f, Blue = 1f, Dome = 1f, Haze, HazeLight = 1f, Meter = 1f;
        public float CloudSize, CloudLit, CloudShade = 1f, CloudSoft = 0.1f, CloudDrift;
        public float Shafts = 1f;
        /// <summary>(next19) The place's own lamps (PlaceDressing's: lanterns, fires) times this: a night's warm pools against its blue.</summary>
        public float Lamps = 1f;
        /// <summary>(next19) The lit paper screens' glow times this (PlaceKit.GlowGain).</summary>
        public float Glow = 1f;

        /// <summary>
        /// The storm breaking (ENV_WEATHER heavy: a dark deck at 0.72 cover, gloom 0.85): a storm-grey sky, the sun through its gaps in broad moving patches over the land, lit
        /// slopes beside dark hollows, shafts in the haze, far hills blue-grey. Judged against the owner's reference for the meadow (next18/ref/meadow-target.png) and the
        /// page's stills at the battle's three poses.
        /// </summary>
        public static PlaceWeatherLook StormBreak = new PlaceWeatherLook
        {
            // (next18 m3 and a10, against the owner's reference and the page: ground luma 58 / 77 / 78 at the three poses, the reference's near land 52, mid 81; the sky a dark deck
            // over the fixed view (top luma 82), the break's glow and shafts toward the sun; a cloud under 700 m at a quarter of the sun put a whole view in its shade)
            Name = "heavy", Exposure = -0.1f, Contrast = 25f, Saturation = -20f, Red = 1.08f, Blue = 0.88f, Dome = 0.3f, Haze = 0.7f, HazeLight = 0.6f, Meter = 0f,
            CloudSize = 500f, CloudLit = 0.5f, CloudShade = 0.4f, CloudSoft = 0.06f, CloudDrift = 6f, Shafts = 6f,
        };

        /// <summary>Any other weather a place has of its own, unlike its root's (Agincourt's overcast): the grade and the haze, no break in the cloud.</summary>
        public static PlaceWeatherLook Own = new PlaceWeatherLook
        {
            Name = "own", Exposure = 0f, Contrast = 10f, Saturation = -35f, Red = 1.05f, Blue = 1f, Dome = 0.45f, Haze = 1.2f, HazeLight = 0.8f, Meter = 0f,
        };

        /// <summary>
        /// (next19) Clear, hazy and dry: the steppe under a high pale sky (the owner's references next18/ref/steppe-sun-behind.png and steppe-facing-sun.png): the sky washed
        /// out toward a milky horizon, the dust's haze over a low flat skyline, the dun ground warm but grey (no sepia, no lawn), the low sun's shadows long and its dust lit
        /// when the view faces it. Shared by every open-air place on a dry ground (planned in the Dust family: Tumu, the Gobi, Carrhae) and by the places that pick it
        /// (<see cref="Picks"/>: the plain); each tunes only its colour and light (<see cref="Tunes"/>).
        /// </summary>
        public static PlaceWeatherLook Steppe = new PlaceWeatherLook
        {
            // (next19 k1, against the references and the page at the fixed pose: Tumu's ground luma 135 against the page's 130 and the reference's 133, its saturation 0.52
            // against the reference's 0.46 (the page's grey 0.18); at -22 and a 1.8 haze it stood washed white, luma 164 under a 195 sky)
            Name = "steppe", Exposure = -0.35f, Contrast = 25f, Saturation = 10f, Red = 1.08f, Blue = 0.86f, Dome = 1f, Haze = 1f, HazeLight = 1f, Meter = 0.5f,
            Shafts = 1.6f,
        };

        /// <summary>
        /// (next19) The blue hour at night with warm local lights (the owner's next18/ref/night-mansion.jpg and night-street-lantern.jpg): a deep blue sky, never black; the
        /// shade a cool blue; the lanterns' pools and the lit shoji strong and warm against it. Every open-air night (the Edo mansion under its snow).
        /// </summary>
        public static PlaceWeatherLook BlueHour = new PlaceWeatherLook
        {
            // (next19 n1/n2: the Edo mansion's snow at luma 70 and saturation 0.66, twice the page's 32 and the reference's 31; a stop and more down it was a flat navy with
            // the lamps' pools lost, so less down, the blue's saturation taken out of the snow and the lamps raised)
            Name = "night", Exposure = -0.75f, Contrast = 25f, Saturation = -30f, Red = 1.02f, Blue = 0.92f, Dome = 1.6f, Haze = 0.8f, HazeLight = 1f, Meter = 0f,
            Shafts = 1f, Lamps = 4f, Glow = 3f,
        };

        /// <summary>The weathers with a finish of their own, by the weather's name.</summary>
        public static readonly Dictionary<string, PlaceWeatherLook> Named = new Dictionary<string, PlaceWeatherLook> { ["heavy"] = StormBreak, ["steppe"] = Steppe, ["night"] = BlueHour };

        /// <summary>(next19) The places that pick a finish by name over a clear sky of their own (the plain's open grassland under the steppe's dry haze).</summary>
        public static readonly Dictionary<string, string> Picks = new Dictionary<string, string> { ["plain"] = "steppe" };

        /// <summary>(next19) The weathers a dry ground (<see cref="For"/>'s dry) is finished as the steppe under.</summary>
        public static readonly string[] DryWeathers = { "clear", "dust" };

        /// <summary>A place's own colour and light over its weather's finish: stops, saturation added, red and blue scaled.</summary>
        public sealed class Tune
        {
            public float Exposure, Saturation, Red = 1f, Blue = 1f;
        }

        /// <summary>The places' tunes, by place key.</summary>
        public static readonly Dictionary<string, Tune> Tunes = new Dictionary<string, Tune>
        {
            // (next19: the plain's olive grassland under the steppe's air: its warmth taken back to the page's olive (the steppe's red and blue on its grass drew a saturated
            // yellow, blue channel 22 of 255))
            ["plain"] = new Tune { Saturation = -25f, Red = 0.95f, Blue = 1.12f },
            // (Carrhae's high noon sun metered a stop under the page's pale Harran plain: luma 71 against 170)
            ["carrhae"] = new Tune { Exposure = 1f, Saturation = -10f },
        };

        /// <summary>
        /// The finish for a place under <paramref name="weatherName"/>: the night's at <paramref name="night"/>; the weather's own where it has one (whether the place
        /// brought it or has it of its own); the steppe's on a <paramref name="dry"/> ground under a clear or dusty sky; the one the place picks (<see cref="Picks"/>);
        /// else <see cref="Own"/> where <paramref name="ownWeather"/>, else null (the place's look as tuned). The place's <see cref="Tune"/> laid over it.
        /// </summary>
        public static PlaceWeatherLook For(string place, string weatherName, bool ownWeather, bool dry = false, bool night = false)
        {
            PlaceWeatherLook look = night ? BlueHour
                : weatherName != null && Named.TryGetValue(weatherName, out PlaceWeatherLook named) ? named
                : dry && weatherName != null && System.Array.IndexOf(DryWeathers, weatherName) >= 0 ? Steppe
                : place != null && Picks.TryGetValue(place, out string pick) && Named.TryGetValue(pick, out PlaceWeatherLook picked) ? picked
                : ownWeather ? Own : null;
            if (look == null || place == null || !Tunes.TryGetValue(place, out Tune tune)) return look;
            PlaceWeatherLook tuned = (PlaceWeatherLook)look.MemberwiseClone();
            tuned.Exposure += tune.Exposure;
            tuned.Saturation += tune.Saturation;
            tuned.Red *= tune.Red;
            tuned.Blue *= tune.Blue;
            return tuned;
        }
    }
}
