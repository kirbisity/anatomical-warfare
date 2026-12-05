using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Env
{
    /// <summary>
    /// The frame's curve and the camera's meter (src/env/post.js envToneOf and envMeter): the constants of the filmic curve for an air state under a weather, and the exposure
    /// for the way the camera looks. Pure; the passes that apply them are EnvPost.
    /// </summary>
    public sealed class EnvTone
    {
        public double Ground, Hazed, Stops, SkyShare, Exposure, Contrast, Sigma, Gain, Saturation, Warmth, Split, Bloom;
        /// <summary>The weather grade's `bloomFrom`, or null: the JS reads `ENV.tone.bloomFrom`, which does not exist (post.js:53), so its tone has undefined there and the pass takes ENV.post.bloomFrom (post.js:408, `tone.bloomFrom ?? tune.bloomFrom`).</summary>
        public double? BloomFrom;
        /// <summary>The share of the sun on the air before the camera (index.js envAirShareAt): 1 where the frame's pass walks the lines.</summary>
        public double AirShare = 1;
    }

    public static class EnvToneMath
    {
        private static double Luma(double[] rgb) => 0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2];

        /// <summary>post.js envToneOf: the curve's constants for an air state (EnvAir.State) under a weather, and what the meter needs.</summary>
        public static EnvTone Of(EnvAirState air, EnvWeather weather, EnvPlace place)
        {
            EnvGrade g = weather.Grade ?? new EnvGrade();
            double ev = g.Ev ?? EnvConfig.Tone.Grade.Ev;
            double contrast = g.Contrast ?? EnvConfig.Tone.Grade.Contrast;
            double saturation = g.Saturation ?? EnvConfig.Tone.Grade.Saturation;
            double whiteLevel = g.White ?? EnvConfig.Tone.Grade.White;
            double warmth = g.Warmth ?? EnvConfig.Tone.Grade.Warmth;
            double split = g.Split ?? EnvConfig.Tone.Grade.Split;
            double open = place?.MeterSky ?? 1;
            double bare = place?.MeterAlbedo ?? EnvConfig.Tone.Grey;
            double soaked = bare * (1 - (1 - EnvConfig.Terrain.WetDarken) * weather.Wet);
            double card = EnvConfig.Tone.Grey + (soaked + (EnvConfig.Air.SnowBounce - soaked) * weather.Snow - EnvConfig.Tone.Grey) * EnvConfig.Tone.GroundSeen;
            var level = new double[3];
            for (int c = 0; c < 3; c++) level[c] = air.SunColour[c] * air.Sun[1] + air.SkyLight[c] * open;
            double n = contrast;
            double grey = JsMath.Pow(EnvConfig.Tone.Grey, n);
            double white = JsMath.Pow(whiteLevel, n);
            double sigma = grey * (1 - EnvConfig.Tone.Grey) / (EnvConfig.Tone.Grey - grey / white);
            return new EnvTone
            {
                Ground = card * JsMath.Pow(Luma(level), 2.2),
                Hazed = air.Extinction != 0 ? 1 - JsMath.Exp(-air.Extinction * EnvConfig.Tone.View) : 0,
                Stops = JsMath.Pow(2, ev),
                SkyShare = place?.MeterFrame ?? EnvConfig.Tone.SkyShare,
                Exposure = 1,
                Contrast = n,
                Sigma = sigma,
                Gain = 1 + sigma / white,
                Saturation = saturation,
                Warmth = warmth,
                Split = split,
                Bloom = g.Bloom ?? 1,
                BloomFrom = g.BloomFrom,
            };
        }

        /// <summary>post.js envMeter: meter the camera for the way it looks (x, z: level, unit or zero) and set tone.Exposure.</summary>
        public static double Meter(EnvTone tone, EnvAirState air, double x, double z)
        {
            double haze = 0, sky;
            var seen = new double[3];
            int across = (int)EnvConfig.Sky.Across;
            double flat = JsMath.Hypot(x, z);
            double cosine = flat > 1e-4 ? Math.Min(1, Math.Max(-1, (x * air.Sun[0] + z * air.Sun[2]) / (flat * JsMath.Hypot(air.Sun[0], air.Sun[2])))) : 0;
            double column = JsMath.Acos(cosine) / Math.PI * (across - 1);
            int left = (int)Math.Min(across - 2, Math.Floor(column));
            for (int c = 0; c < 3; c++)
            {
                double a = air.Table[left * 4 + c];
                seen[c] = (a + (air.Table[left * 4 + 4 + c] - a) * (column - left)) / 255 * EnvConfig.Sky.Most * (air.Night != null ? air.Night.Sky[c] : 1);
            }
            sky = JsMath.Pow(Luma(seen), 2.2);
            if (tone.Hazed > 0.01) haze = JsMath.Pow(Luma(seen) * (1 - EnvConfig.Air.ShadeBeam * (1 - tone.AirShare)), 2.2);
            double land = tone.Ground + (Math.Min(haze, tone.Ground * EnvConfig.Tone.HazeMost) - tone.Ground) * tone.Hazed;
            double total = land + Math.Max(0, sky - tone.Ground * EnvConfig.Tone.SkyOver) * tone.SkyShare * (1 - tone.Hazed);
            tone.Exposure = JsMath.Pow(EnvConfig.Tone.Grey * EnvConfig.Tone.Meter / total, EnvConfig.Tone.Adapt) * tone.Stops;
            return tone.Exposure;
        }
    }
}
