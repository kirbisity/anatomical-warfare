using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Env
{
    /// <summary>A radiance function of the unit direction (JS axes): writes display values into the three-element array.</summary>
    public delegate void Radiance(double x, double y, double z, double[] rgb);

    /// <summary>
    /// The pure half of the realistic look (src/looks/probe-lite.js): a procedural sky as a function of direction (`probeLiteSky`), the indoor hall's (`probeLiteHall`) and the
    /// projection of either onto the nine coefficients of a light probe (`probeLiteProject`; three's LightProbe basis, so the shader's irradiance is the page's).
    /// </summary>
    public static class ProbeLite
    {
        private static double Smooth(double a, double b, double x)
        {
            double t = Math.Min(1, Math.Max(0, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        private static double Mix(double a, double b, double t) => a + (b - a) * t;

        /// <summary>Sky radiance (display values) in direction (x, y, z), unit, for one of the look's kinds of sky (probe-lite.js probeLiteSky).</summary>
        public static void Sky(ProbeSky sky, double x, double y, double z, double[] sun, bool withSun, double[] outRgb)
        {
            double up = JsMath.Pow(Math.Max(y, 0), 0.5);
            double glow = JsMath.Exp(-Math.Max(y, 0) * 9) * 0.6;
            double s = Math.Max(x * sun[0] + y * sun[1] + z * sun[2], 0);
            double s5 = s * s * s * s * s;
            double s40 = JsMath.Pow(s, 40);
            double disc = withSun ? Smooth(0.9993, 0.9997, s) * 3 : 0;
            double below = Smooth(0, sky.GroundHaze ? 0.05 : 0.12, -y);
            for (int c = 0; c < 3; c++)
            {
                double v = Mix(sky.Horizon[c], sky.Zenith[c], up);
                v = Mix(v, sky.Haze[c], glow);
                v += sky.SunColour[c] * (0.22 * s5 + 0.35 * s40 + disc);
                double ground = sky.GroundHaze ? sky.Horizon[c] : sky.Ground[c];
                outRgb[c] = Mix(v, ground, below);
            }
        }

        /// <summary>The indoor "sky": a dark hall with warm panels overhead (probe-lite.js probeLiteHall).</summary>
        public static void Hall(ProbeHall light, double x, double y, double z, double[] outRgb)
        {
            double[] bg = light.HallBase;
            double panel = Math.Max(0, y - 0.45) / 0.55;
            double warm = JsMath.Pow(panel, 2.5);
            double ringLights = JsMath.Exp(-JsMath.Pow((y - 0.35) * 6, 2)) * (0.5 + 0.5 * JsMath.Cos(JsMath.Atan2(z, x) * 4));
            double floor = Smooth(0, 0.3, -y);
            for (int c = 0; c < 3; c++)
            {
                double v = bg[c] + light.Panel[c] * warm + light.Panel[c] * 0.35 * ringLights;
                v = Mix(v, light.Bounce != null ? light.Bounce[c] : bg[c] * 0.4, floor);
                outRgb[c] = v;
            }
        }

        /// <summary>
        /// Project a radiance function onto the nine coefficients of a LightProbe (probe-lite.js probeLiteProject: 12 x 24 samples): 27 doubles, coefficient k's
        /// red, green and blue at 3k, 3k + 1, 3k + 2.
        /// </summary>
        public static double[] Project(Radiance radiance)
        {
            var rgb = new double[3];
            const int nTheta = 12, nPhi = 24;
            var basis = new double[9];
            var sh = new double[27];
            for (int a = 0; a < nTheta; a++)
            {
                double theta = (a + 0.5) / nTheta * Math.PI;
                double weight = JsMath.Sin(theta) * (Math.PI / nTheta) * (2 * Math.PI) / nPhi;
                for (int b = 0; b < nPhi; b++)
                {
                    double phi = (b + 0.5) / nPhi * 2 * Math.PI;
                    double x = JsMath.Sin(theta) * JsMath.Cos(phi);
                    double y = JsMath.Cos(theta);
                    double z = JsMath.Sin(theta) * JsMath.Sin(phi);
                    radiance(x, y, z, rgb);
                    basis[0] = 0.282095;
                    basis[1] = 0.488603 * y;
                    basis[2] = 0.488603 * z;
                    basis[3] = 0.488603 * x;
                    basis[4] = 1.092548 * x * y;
                    basis[5] = 1.092548 * y * z;
                    basis[6] = 0.315392 * (3 * z * z - 1);
                    basis[7] = 1.092548 * x * z;
                    basis[8] = 0.546274 * (x * x - y * y);
                    for (int k = 0; k < 9; k++) sh[k * 3] += rgb[0] * basis[k] * weight;
                    for (int k = 0; k < 9; k++) sh[k * 3 + 1] += rgb[1] * basis[k] * weight;
                    for (int k = 0; k < 9; k++) sh[k * 3 + 2] += rgb[2] * basis[k] * weight;
                }
            }
            return sh;
        }

        /// <summary>three's shGetIrradianceAt (r128) on the processor, for the shader's test: the irradiance at a unit normal (JS axes).</summary>
        public static void Irradiance(double[] sh, double x, double y, double z, double[] outRgb)
        {
            for (int c = 0; c < 3; c++)
            {
                double r = sh[c] * 0.886227;
                r += sh[3 + c] * 2.0 * 0.511664 * y;
                r += sh[6 + c] * 2.0 * 0.511664 * z;
                r += sh[9 + c] * 2.0 * 0.511664 * x;
                r += sh[12 + c] * 2.0 * 0.429043 * x * y;
                r += sh[15 + c] * 2.0 * 0.429043 * y * z;
                r += sh[18 + c] * (0.743125 * z * z - 0.247708);
                r += sh[21 + c] * 2.0 * 0.429043 * x * z;
                r += sh[24 + c] * 0.429043 * (x * x - y * y);
                outRgb[c] = r;
            }
        }
    }
}
