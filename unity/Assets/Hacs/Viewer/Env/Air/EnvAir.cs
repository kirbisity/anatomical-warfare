using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Env
{
    /// <summary>
    /// The light of an open-air place (src/env/air.js, the processor's half): the sun through the air, the sky that air makes of it as a 64 x 32 table, the haze, the
    /// light probe's sky and the cloud's colours. Pure doubles, in the JS's axes; ported in the source's order of operations (the transcendentals through JsMath).
    /// </summary>
    public sealed class EnvAirState
    {
        public double[] Sun;                 // unit direction to the sun (or the moon by night)
        public double SunMass, SunShare;
        public double[] SunColour;           // the sun's light on the ground (display)
        public double HazeDepth, Cover;
        public double[] Form;                // [small lumps' share, how far in a base is dark, the edge's width]
        public double Gloom, Lid;
        public double[] Overcast;
        public double HazeHeight, Visibility;
        public int? Tint;
        public double Strewn, Extinction;
        public double[] HazeHue, Rayleigh;
        public byte[] Table;                 // across x up x 4
        public EnvNightState Night;
        public double[] SkyLight, Horizon, Bounce, CloudLit, CloudDark;
    }

    /// <summary>air.js envNightOf: ENV.night with a place's `night` over it.</summary>
    public sealed class EnvNightState
    {
        public double[] Light, Fill, Sky;
        public double Clouds, Stars, MoonPhase, MoonSize, MoonBright;
    }

    public static class EnvAir
    {
        private const double Deg = Math.PI / 180;

        /// <summary>Relative air mass toward `sine` of elevation (1 overhead, about 38 at the horizon).</summary>
        public static double AirMass(double sine)
        {
            double[] k = EnvConfig.Air.AirMass;
            double zenith = JsMath.Acos(Math.Min(1, Math.Max(0, sine))) / Deg;
            return 1 / (Math.Max(0, sine) + k[0] * JsMath.Pow(k[1] - zenith, -k[2]));
        }

        private static double Display(double radiance) =>
            JsMath.Pow(1 - JsMath.Exp(-EnvConfig.Air.SkyExposure * Math.Max(0, radiance)), 1 / EnvConfig.Air.SkyGamma);

        /// <summary>The sky's colour (display values) toward the unit direction (x, y, z) (air.js envSkyRadiance).</summary>
        public static void SkyRadiance(EnvAirState air, double x, double y, double z, double[] outRgb)
        {
            double sine = Math.Max(0, y);
            double mass = AirMass(sine);
            double cosine = Math.Min(1, Math.Max(-1, x * air.Sun[0] + y * air.Sun[1] + z * air.Sun[2]));
            double rayleigh = 0.75 * (1 + cosine * cosine);
            double g = EnvConfig.Air.HazeForward;
            double mie = (1 - g * g) / JsMath.Pow(1 + g * g - 2 * g * cosine, 1.5);
            double[] path = EnvConfig.Air.SkyPathShare;
            double share = path[0] + (path[1] - path[0]) * sine;
            double strewn = EnvConfig.Air.SunPower * air.SunShare * air.Sun[1] * (1 - JsMath.Exp(-air.HazeDepth * (1 - g * g) * air.SunMass)) * EnvConfig.Air.HazeStrewn;
            double lid = JsMath.Pow((1 + 2 * sine) / 3, 1 / 2.2);
            for (int channel = 0; channel < 3; channel++)
            {
                double depthR = EnvConfig.Air.RayleighDepth[channel];
                double depth = depthR + air.HazeDepth;
                double scattered = 1 - JsMath.Exp(-depth * mass);
                double reaching = EnvConfig.Air.SunPower * air.SunShare * JsMath.Exp(-depth * air.SunMass * share);
                double single = (reaching * (depthR * rayleigh + air.HazeDepth * mie) + strewn * JsMath.Exp(-depthR * air.SunMass * share) * air.HazeDepth) * scattered / depth;
                double many = EnvConfig.Air.SunPower * (0.35 + 0.65 * air.SunShare) * JsMath.Exp(-depth * air.SunMass * share) * scattered * EnvConfig.Air.MultiScatter * (depthR / EnvConfig.Air.RayleighDepth[2] + 0.35);
                double clear = Display(single + many);
                double grey = air.Overcast[channel] * lid;
                outRgb[channel] = clear + (grey - clear) * air.Lid;
            }
        }

        /// <summary>The unit way to the sun of an azimuth (rad) and an elevation (degrees): [x, y, z].</summary>
        public static double[] SunWay(double azimuth, double elevationDegrees)
        {
            double elevation = elevationDegrees * Deg;
            return new[] { JsMath.Cos(azimuth) * JsMath.Cos(elevation), JsMath.Sin(elevation), JsMath.Sin(azimuth) * JsMath.Cos(elevation) };
        }

        /// <summary>The way the place's key light stands (air.js envKeyOf): the sun, or by night the moon. [azimuth, elevation].</summary>
        public static double[] KeyOf(EnvPlace place) =>
            place.Night != null && place.Night.MoonAzimuth.HasValue ? new[] { place.Night.MoonAzimuth.Value, place.Night.MoonElevation.Value } : new[] { place.SunAzimuth, place.SunElevation };

        /// <summary>air.js envNightOf: null by day.</summary>
        public static EnvNightState NightOf(EnvPlace place)
        {
            if (place.Night == null) return null;
            EnvNight n = place.Night;
            return new EnvNightState
            {
                Light = n.Light ?? EnvConfig.Night.Light,
                Fill = n.Fill ?? EnvConfig.Night.Fill,
                Sky = n.Sky ?? EnvConfig.Night.Sky,
                Clouds = n.Clouds ?? EnvConfig.Night.Clouds,
                Stars = n.Stars ?? EnvConfig.Night.Stars,
                MoonPhase = n.MoonPhase ?? EnvConfig.Night.Moon.Phase,
                MoonSize = n.MoonSize ?? EnvConfig.Night.Moon.Size,
                MoonBright = n.MoonBright ?? EnvConfig.Night.Moon.Bright,
            };
        }

        /// <summary>The wetness times the gloom from which a wet sky starts to close, and the span over which it closes fully (see <see cref="LidOf"/>).</summary>
        public const double WetLidFrom = 0.12, WetLidSpan = 0.15;

        /// <summary>
        /// How closed the sky is (0 open, 1 a grey lid): air.js's (cover - 0.7) / 0.3, or a wet and gloomy weather's, whichever is more. A weather that wets the
        /// ground under a gloom (showers, the canal town's mist and rain) is a grey sky, whatever its cloud cover: the source's cover for them (0.42 to 0.66) left the
        /// clear blue between the clouds, so a rain fell from a blue sky. A dry weather (wet 0) or a bright wet one (the open air's mist, gloom 0) is as the source has it.
        /// </summary>
        public static double LidOf(double cover, EnvWeather weather) => Math.Min(1, Math.Max(0, Math.Max((cover - 0.7) / 0.3, WetLid(weather))));

        /// <summary>The wet gloom's own lid (0..1): wetness times gloom past <see cref="WetLidFrom"/>.</summary>
        public static double WetLid(EnvWeather weather) => Math.Min(1, Math.Max(0, (weather.Wet * weather.Gloom - WetLidFrom) / WetLidSpan));

        /// <summary>The share of the sun a wet lid takes away: under it the sun is a pale disc through the cloud, the light the lid's grey fill (the source's 0.85-0.9 sun lit a rain as a clear day).</summary>
        public const double WetVeil = 0.75;

        /// <summary>
        /// The sun's share through the weather: its own, veiled by the wet lid past the cloud cover's own (<see cref="WetVeil"/>). A dry weather, and a closed one
        /// whose low sun the source gives already (overcast, rain), are as the source has them.
        /// </summary>
        public static double SunThrough(double cover, EnvWeather weather) =>
            weather.Sun * (1 - WetVeil * Math.Max(0, WetLid(weather) - Math.Min(1, Math.Max(0, (cover - 0.7) / 0.3))));

        /// <summary>Everything the light needs, from a place's description and the weather on it (air.js envAirState).</summary>
        public static EnvAirState State(EnvPlace place, EnvWeather weather)
        {
            double azimuth = KeyOf(place)[0];
            double[] key = KeyOf(place);
            double[] sun = SunWay(key[0], key[1]);
            double cover = weather.Cover ?? place.CloudCover;
            double visibility = weather.Visibility ?? place.AirVisibility;
            double hazeHeight = weather.HazeHeight ?? place.AirHazeHeight;
            var air = new EnvAirState
            {
                Sun = sun,
                SunMass = AirMass(sun[1]),
                SunShare = SunThrough(cover, weather),
                HazeDepth = EnvConfig.Air.Koschmieder / visibility * hazeHeight,
                Cover = cover,
                Gloom = weather.Gloom,
                Lid = LidOf(cover, weather),
                HazeHeight = hazeHeight,
                Visibility = visibility,
                Tint = weather.Tint,
            };
            double deck = weather.Deck ?? place.CloudDeck ?? 0;
            air.Form = new[]
            {
                EnvConfig.Clouds.Ragged * (1 + deck * (EnvConfig.Clouds.Deck - 1)),
                EnvConfig.Clouds.BaseAt * (1 + deck * (EnvConfig.Clouds.DeckBase - 1)),
                1 * (1 + deck * (EnvConfig.Clouds.DeckEdge - 1)),
            };
            air.Overcast = new double[3];
            double[] overcast = { 0.8, 0.83, 0.88 };
            for (int c = 0; c < 3; c++) air.Overcast[c] = overcast[c] * EnvConfig.Sky.Overcast * (1 - 0.55 * weather.Gloom);

            double wide = 1 - EnvConfig.Air.HazeForward * EnvConfig.Air.HazeForward;
            air.SunColour = new double[3];
            for (int c = 0; c < 3; c++)
                air.SunColour[c] = EnvConfig.Air.SunGain * air.SunShare * (weather.Beam != null ? weather.Beam[c] : 1)
                    * JsMath.Pow(EnvConfig.Air.SunPower * JsMath.Exp(-(EnvConfig.Air.RayleighDepth[c] + air.HazeDepth * wide) * air.SunMass), 1 / 2.2);
            air.Strewn = 1 - JsMath.Exp(-air.HazeDepth * wide * air.SunMass);
            air.Extinction = EnvConfig.Air.Koschmieder / air.Visibility;
            air.HazeHue = new double[3];
            for (int c = 0; c < 3; c++) air.HazeHue[c] = JsMath.Pow(EnvConfig.Air.Wavelengths[1] / EnvConfig.Air.Wavelengths[c], weather.Fine);
            air.Rayleigh = (double[])EnvConfig.Air.RayleighPerMetre.Clone();

            int across = (int)EnvConfig.Sky.Across, up = (int)EnvConfig.Sky.Up;
            var table = new byte[across * up * 4];
            var rgb = new double[3];
            var skyLight = new double[3];
            var horizon = new double[3];
            double weight = 0;
            double tintR = 0, tintG = 0, tintB = 0;
            if (air.Tint.HasValue)
            {
                tintR = ((air.Tint.Value >> 16) & 255) / 255.0;
                tintG = ((air.Tint.Value >> 8) & 255) / 255.0;
                tintB = (air.Tint.Value & 255) / 255.0;
            }
            double most = EnvConfig.Sky.Most;
            for (int row = 0; row < up; row++)
            {
                double v = (double)row / (up - 1);
                double sine = v * v;
                double cosine = JsMath.Sqrt(1 - sine * sine);
                for (int column = 0; column < across; column++)
                {
                    double turn = (double)column / (across - 1) * Math.PI + azimuth;
                    SkyRadiance(air, JsMath.Cos(turn) * cosine, sine, JsMath.Sin(turn) * cosine, rgb);
                    if (air.Tint.HasValue)
                    {
                        double low = 0.75 * JsMath.Exp(-sine * 6);
                        rgb[0] += (tintR * (0.5 + 0.5 * rgb[0]) - rgb[0]) * low;
                        rgb[1] += (tintG * (0.5 + 0.5 * rgb[1]) - rgb[1]) * low;
                        rgb[2] += (tintB * (0.5 + 0.5 * rgb[2]) - rgb[2]) * low;
                    }
                    int at = (row * across + column) * 4;
                    for (int c = 0; c < 3; c++) table[at + c] = (byte)Math.Floor(Math.Min(1, rgb[c] / most) * 255 + 0.5);
                    table[at + 3] = 255;
                    double band = sine * v;
                    for (int c = 0; c < 3; c++) skyLight[c] += Math.Min(most, rgb[c]) * band;
                    weight += band;
                    if (row == 0) for (int c = 0; c < 3; c++) horizon[c] += Math.Min(most, rgb[c]) / across;
                }
            }
            air.Table = table;
            EnvNightState night = NightOf(place);
            air.Night = night;
            if (night != null)
            {
                for (int c = 0; c < 3; c++)
                {
                    air.SunColour[c] *= night.Light[c];
                    skyLight[c] *= night.Fill[c];
                    horizon[c] *= night.Sky[c];
                }
            }
            double clouded = 1 - 0.25 * cover * (0.4 + weather.Gloom);
            air.SkyLight = new double[3];
            for (int c = 0; c < 3; c++) air.SkyLight[c] = Math.Min(1, skyLight[c] / weight * clouded * EnvConfig.Air.SkyFill);
            air.Horizon = horizon;
            double bare = place.GroundAlbedo ?? EnvConfig.Air.Bounce;
            double thrown = bare + (EnvConfig.Air.SnowBounce - bare) * weather.Snow;
            double[] cast = place.GroundCast ?? new double[] { 1, 1, 1 };
            air.Bounce = new double[3];
            for (int c = 0; c < 3; c++) air.Bounce[c] = thrown * (air.SkyLight[c] + air.SunColour[c] * sun[1]) * (1 + (cast[c] - 1) * (1 - weather.Snow));
            air.CloudLit = new double[3];
            for (int c = 0; c < 3; c++)
                air.CloudLit[c] = Math.Min(EnvConfig.Air.CloudMost, 0.72 * air.SunColour[c] / Math.Max(0.05, air.SunShare) * Math.Max(air.SunShare, 0.45) + 0.42 * air.SkyLight[c]);
            double skyMean = (air.SkyLight[0] + air.SkyLight[1] + air.SkyLight[2]) / 3;
            air.CloudDark = new double[3];
            for (int c = 0; c < 3; c++) air.CloudDark[c] = (0.55 * skyMean + 0.45 * air.SkyLight[c]) * EnvConfig.Air.CloudBase * (1.15 - 0.8 * weather.Gloom);
            for (int c = 0; c < 3; c++)
            {
                air.CloudLit[c] += (air.Overcast[c] * (1 + EnvConfig.Air.LidGrain) - air.CloudLit[c]) * air.Lid;
                air.CloudDark[c] += (air.Overcast[c] * (1 - EnvConfig.Air.LidGrain) - air.CloudDark[c]) * air.Lid;
                if (night != null)
                {
                    air.CloudLit[c] *= night.Clouds;
                    air.CloudDark[c] *= night.Clouds;
                }
            }
            return air;
        }

        /// <summary>
        /// (12-21) The page's sun over its sky on level ground, as the page's renderer lights a matte face (three r128, legacy lights): the sun's luminance times the
        /// sine of its height against the sky's irradiance on the level divided by pi (the light probe's), the probe at the place's meter share. Canton's clear forenoon
        /// is 1.2 (the sunlit grass 2.2 times its shade), Pavia's mist 0.57, a closed sky near 0. A light rig in other units (the director's family look) keeps the page's
        /// light-dark balance by setting its fill to its own sun on the level over this.
        /// </summary>
        public static double SunOverSky(EnvAirState air, double meter = 1)
        {
            const int rows = 24, columns = 48;
            var rgb = new double[3];
            double sky = 0;
            for (int i = 0; i < rows; i++)
            {
                double th = (i + 0.5) / rows * Math.PI / 2, y = Math.Cos(th), ring = Math.Sin(th) * (Math.PI / 2 / rows) * (2 * Math.PI / columns);
                for (int j = 0; j < columns; j++)
                {
                    double ph = (j + 0.5) / columns * 2 * Math.PI;
                    SkyAt(air, Math.Sin(th) * Math.Cos(ph), y, Math.Sin(th) * Math.Sin(ph), rgb);
                    sky += (0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2]) * y * ring;
                }
            }
            double sun = (0.2126 * air.SunColour[0] + 0.7152 * air.SunColour[1] + 0.0722 * air.SunColour[2]) * Math.Max(0, air.Sun[1]);
            return sky * meter > 1e-9 ? Math.PI * sun / (sky * meter) : 0;
        }

        /// <summary>The table read on the processor, with the ground below the horizon (for the light probe; air.js envSkyAt).</summary>
        public static void SkyAt(EnvAirState air, double x, double y, double z, double[] outRgb)
        {
            if (y < 0)
            {
                double down = Math.Min(1, -y * 3);
                SkyAt(air, x, 0, z, outRgb);
                for (int c = 0; c < 3; c++) outRgb[c] += (air.Bounce[c] * 1.6 - outRgb[c]) * down;
                return;
            }
            int across = (int)EnvConfig.Sky.Across, up = (int)EnvConfig.Sky.Up;
            double flat = JsMath.Hypot(x, z);
            if (flat == 0) flat = 1;
            double cosine = Math.Min(1, Math.Max(-1, (x * air.Sun[0] + z * air.Sun[2]) / (flat * JsMath.Hypot(air.Sun[0], air.Sun[2]))));
            int column = (int)Math.Floor(JsMath.Acos(cosine) / Math.PI * (across - 1) + 0.5);
            int row = (int)Math.Floor(JsMath.Sqrt(Math.Min(1, y)) * (up - 1) + 0.5);
            int at = (row * across + column) * 4;
            for (int c = 0; c < 3; c++) outRgb[c] = air.Table[at + c] / 255.0 * EnvConfig.Sky.Most * (air.Night != null ? air.Night.Fill[c] : 1);
        }
    }
}
