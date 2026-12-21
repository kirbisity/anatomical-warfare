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

        // (Next, by the owner's references in next18/ref, into the same table: a clear hazy dry finish for the steppe (Tumu, Mobei, Carrhae, the plain: ENV_WEATHER clear
        // and dust) is a PlaceWeatherLook with no cloud cookie, a warm low-saturation grade, Haze over 1 in a dust-tinted horizon (HazeLight) and Shafts for the low sun's
        // dust; a blue-hour night with warm local lights (the Edo mansion, the night towns) is one keyed by the night weather, its grade lifting the dome to a blue
        // floor (Dome over 1, Blue over 1) with the lamps' and shoji's warmth left to the local lights. Each place then tunes only its colour and light (Tunes).)
        /// <summary>The weathers with a finish of their own, by the weather's name.</summary>
        public static readonly Dictionary<string, PlaceWeatherLook> Named = new Dictionary<string, PlaceWeatherLook> { ["heavy"] = StormBreak };

        /// <summary>A place's own colour and light over its weather's finish: stops, saturation added, red and blue scaled.</summary>
        public sealed class Tune
        {
            public float Exposure, Saturation, Red = 1f, Blue = 1f;
        }

        /// <summary>The places' tunes, by place key.</summary>
        public static readonly Dictionary<string, Tune> Tunes = new Dictionary<string, Tune>();

        /// <summary>
        /// The finish for a place under <paramref name="weatherName"/>: the weather's own where it has one (whether the place brought it or has it of its own), else
        /// <see cref="Own"/> where <paramref name="ownWeather"/>, else null (the place's look as tuned); the place's <see cref="Tune"/> laid over it.
        /// </summary>
        public static PlaceWeatherLook For(string place, string weatherName, bool ownWeather)
        {
            PlaceWeatherLook look = weatherName != null && Named.TryGetValue(weatherName, out PlaceWeatherLook named) ? named : ownWeather ? Own : null;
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
