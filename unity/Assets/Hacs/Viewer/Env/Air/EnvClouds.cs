using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Env
{
    /// <summary>
    /// The processor's reading of the wind's gusts and the cloud sheet (src/env/index.js envGustAt, envCloudBroadAt, envCloudDepthAt, envCloudShareAt, envAirShareAt; not exported
    /// there), the same field the shaders read (HacsEnv.cginc envGust, envCloudBroad, envSunShare), so a cloud's shadow on a fighter and on the land are one shadow. In the JS's axes.
    /// </summary>
    public static class EnvClouds
    {
        public static double Ease(double from, double to, double value)
        {
            double t = Math.Min(1, Math.Max(0, (value - from) / (to - from)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>The gust pattern at a point of the ground and a moment: the local speed over the mean (index.js envGustAt). The wind is its unit way (x, z), speed (m/s) and gustiness.</summary>
        public static double GustAt(double windX, double windZ, double windSpeed, double windGust, double time, double x, double z)
        {
            double px = x - windX * windSpeed * time, pz = z - windZ * windSpeed * time;
            double along = px * windX + pz * windZ;
            double across = (-px * windZ + pz * windX) / EnvConfig.Wind.Across;
            double front = AirNoise.At(along / (EnvConfig.Wind.Long * 16), across / (EnvConfig.Wind.Long * 16), 0);
            double paw = AirNoise.At(along / (EnvConfig.Wind.Short * 16) + 0.31, across / (EnvConfig.Wind.Short * 16) + 0.67, 1);
            return Math.Max(0, 1 + EnvConfig.Wind.Depth * windGust * ((front * 0.65 + paw * 0.35) - 0.5) * 2);
        }

        /// <summary>The cloud sheet's broad masses (index.js envCloudBroadAt).</summary>
        public static double BroadAt(double sheetX, double sheetZ)
        {
            double fields = AirNoise.At((0.8 * sheetX - 0.6 * sheetZ) * 0.0291 + 0.21, (0.6 * sheetX + 0.8 * sheetZ) * 0.0291 + 0.63, 0);
            return AirNoise.At(sheetX * 0.125, sheetZ * 0.125, 2) + (fields - 0.5) * EnvConfig.Clouds.Fields;
        }

        /// <summary>How far inside the cloud a sheet point is, below 0 a gap (index.js envCloudDepthAt); without grain the broad masses alone.</summary>
        public static double DepthAt(EnvAirState air, double sheetX, double sheetZ, bool grain = false)
        {
            double broad = BroadAt(sheetX, sheetZ);
            double fine = grain ? 0.5 + (AirNoise.At(sheetX * 0.53 + 0.37 + broad * 0.12, sheetZ * 0.53 + 0.11 + broad * 0.12, 3) - 0.5) * (air.Form[0] / 0.32) : 0.5;
            return broad * 0.68 + fine * 0.32 - (0.74 + (0.26 - 0.74) * air.Cover);
        }

        /// <summary>How much of the sun the clouds leave at a point (the floor's middle if none is given; index.js envCloudShareAt).</summary>
        public static double ShareAt(EnvAirState air, double travelX, double travelZ, double strength, double x = 0, double y = 0, double z = 0)
        {
            if (strength <= 0) return 1;
            double slant = (EnvConfig.Clouds.Height - y) / Math.Max(air.Sun[1], 0.12);
            return 1 - strength * Ease(-0.12, 0.16, DepthAt(air, (x + air.Sun[0] * slant) / EnvConfig.Clouds.Scale - travelX, (z + air.Sun[2] * slant) / EnvConfig.Clouds.Scale - travelZ));
        }

        /// <summary>
        /// The share of the sun on the air before the camera (index.js envAirShareAt), the cloud alone shading it: the mean along the first ENV.tone.view m of the way it looks, each stretch by the light
        /// it sends the eye. (The JS also reads the crowns' cover off the near map for the points inside it; with no near map set the place is open ground and the crowns add nothing: the terrain
        /// slice adds that read where it sets the map.) eye and look in JS axes.
        /// </summary>
        public static double AirShareAt(EnvAirState air, double eyeX, double eyeY, double eyeZ, double lookX, double lookY, double lookZ, double travelX, double travelZ, double strength, double extinction)
        {
            double depth = extinction * EnvConfig.Tone.View;
            double gone = 1 - JsMath.Exp(-depth);
            int steps = (int)EnvConfig.Air.ShadeSteps[0];
            double sum = 0;
            for (int step = 0; step < steps; step++)
            {
                double u = (step + 0.5) / steps;
                double along = (depth > 1e-3 ? -JsMath.Log(1 - u * gone) / depth : u) * EnvConfig.Tone.View;
                double x = eyeX + lookX * along, z = eyeZ + lookZ * along;
                double back = air.Strewn;
                sum += ShareAt(air, travelX, travelZ, strength, x + (eyeX - x) * back, eyeY + lookY * along * (1 - back), z + (eyeZ - z) * back);
            }
            return sum / steps;
        }
    }
}
