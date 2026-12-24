using System;
using Hacs.Sim.Foundation;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>The painted scalp's numbers (photohair.js photoScalp): the front hairline (atlas row), the temple's recession, the sideburn's and the nape's rows, the density, the crown's bare share and the shader's seed.</summary>
    public struct Scalp
    {
        public double Hairline, Temple, Sideburn, Nape, Density, Crown, Seed;
    }

    /// <summary>
    /// The painted head of a crowd man and the scalp the shader paints (src/photohair.js photoScalp and scalpCover, photoface.js paintFromFace, and
    /// face.js :641-662, which seeds the scalp's draws from the cast's detail seed and paints a crowd head's vertex colours).
    /// </summary>
    public static class HeadPaint
    {
        // PHOTO_HAIR
        private const double Nape = 0.64, NapeFade = 0.085, SidebornBase = 0.5;
        private const double TempleFrom = 0.115, TempleTo = 0.235, TemplePower = 1.7;

        private static double Hairline(string length)
        {
            switch (length)
            {
                case "crop": return 0.225;
                case "short": return 0.215;
                case "medium": return 0.205;
                case "long": return 0.2;
                case "tied": return 0.205;
                default: return double.NaN;
            }
        }

        private static double Smooth(double a, double b, double x)
        {
            double t = Math.Min(1, Math.Max(0, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>face.js :633-638's generator: a Lehmer seeded by the cast's detail seed.</summary>
        public sealed class Draws
        {
            private double _seed;
            public Draws(double detailSeed) { _seed = Math.Floor(detailSeed * 1e4) + 1; }
            public double Next()
            {
                _seed = (_seed * 16807) % 2147483647;
                return _seed / 2147483647;
            }
        }

        /// <summary>photoScalp for the cast's style (its length class, shaved pate and stubble: recorded), sex and age, drawing from <paramref name="random"/> as the page does.</summary>
        public static Scalp ScalpOf(string length, string shaved, double stubble, bool female, double age, Draws random)
        {
            if (length == "bald") return new Scalp { Hairline = 0.2, Temple = 0, Sideburn = 0.5, Nape = Nape, Density = 0, Crown = 0, Seed = random.Next() * 50 };
            if (shaved == "pate" || shaved == "front" || shaved == "band")
            {
                double hairline = shaved == "band" ? 0.2 : 0;
                double sideburn = SidebornBase + 0.03 * random.Next();
                return new Scalp { Hairline = hairline, Temple = 0, Sideburn = sideburn, Nape = Nape + 0.02, Density = 1, Crown = 1, Seed = random.Next() * 50 };
            }
            double balding = female ? 0 : Math.Min(1, Math.Max(0, (age - 38) / 32)) * (0.4 + 0.6 * random.Next());
            var s = new Scalp();
            s.Hairline = Hairline(length) + 0.05 * balding + (random.Next() - 0.5) * 0.01;
            s.Temple = (female ? 0.008 : 0.02) + 0.06 * balding + 0.01 * random.Next();
            s.Sideburn = female ? 0.44 : SidebornBase + 0.03 * random.Next();
            s.Nape = Nape + (length == "crop" ? -0.03 : 0.02);
            s.Density = length == "crop" ? (stubble >= 0 ? stubble : 0.8) : 1;
            s.Crown = 0.8 * Math.Max(0, balding - 0.3);
            s.Seed = random.Next() * 50;
            return s;
        }

        /// <summary>scalpCover: how much hair covers the scalp at an atlas place (no noise).</summary>
        public static double Cover(double u, double v, in Scalp scalp)
        {
            double du = Math.Abs(u - 0.5);
            double row = 1 - v;
            double front = scalp.Hairline + scalp.Temple * Smooth(0.03, 0.1, du) * (1 - Smooth(0.12, 0.16, du));
            double side = front + (scalp.Sideburn - front) * JsMath.Pow(Smooth(TempleFrom, TempleTo, du), TemplePower);
            double line = side + (scalp.Nape - side) * Smooth(0.24, 0.32, du);
            double ear = Smooth(1, 0.6, JsMath.Hypot((du - 0.258) / 0.035, (row - 0.48) / 0.09));
            double crown = 1 - scalp.Crown * Smooth(0.16, 0, row);
            double fade = NapeFade * Smooth(0.26, 0.34, du);
            return Smooth(line + 0.012, line - 0.018 - fade, row) * (1 - ear) * crown * scalp.Density;
        }

        /// <summary>
        /// paintFromFace: the vertices' colours from the face's thumbnail at their texture coordinates, times the skin and times what the vertex colours
        /// already hold (<paramref name="before"/>: the body's marks and the face's shadow, or null for white). Float32, as the JS's Float32Array.
        /// </summary>
        public static float[] FromFace(FaceData data, FaceCast cast, double[] uvs, float[] before)
        {
            int count = uvs.Length / 2;
            int width = data.ThumbWidth, height = data.ThumbHeight;
            double scale = 1 / (255 * data.Neutral);
            Color32 tone = cast.Tone;
            double[] skin = { tone.r / 255.0, tone.g / 255.0, tone.b / 255.0 };
            byte[] thumb = data.Thumbs[cast.Face];
            var colours = new float[count * 3];
            for (int index = 0; index < count; index++)
            {
                double u = uvs[index * 2], v = uvs[index * 2 + 1];
                int x = (int)Math.Min(width - 1, Math.Max(0, Math.Floor((((u % 1) + 1) % 1) * width)));
                int y = (int)Math.Min(height - 1, Math.Max(0, Math.Floor((1 - v) * height)));
                int a = (y * width + x) * 3;
                for (int channel = 0; channel < 3; channel++)
                {
                    double mark = before != null ? before[index * 3 + channel] : 1;
                    colours[index * 3 + channel] = (float)Math.Min(1, thumb[a + channel] * scale * skin[channel] * mark);
                }
            }
            return colours;
        }

        /// <summary>face.js :654-662: a crowd's head's scalp painted into its vertex colours (<paramref name="colours"/> changed in place).</summary>
        public static void PaintScalp(float[] colours, double[] uvs, in Scalp scalp, Color32 paint)
        {
            int count = uvs.Length / 2;
            double[] hair = { paint.r / 255.0, paint.g / 255.0, paint.b / 255.0 };
            for (int index = 0; index < count; index++)
            {
                double cover = Cover(uvs[index * 2], uvs[index * 2 + 1], scalp);
                for (int channel = 0; channel < 3; channel++)
                {
                    double was = colours[index * 3 + channel];
                    colours[index * 3 + channel] = (float)(was + (hair[channel] - was) * cover);
                }
            }
        }

        /// <summary>(lane hair) A short cut's scalp with no balding: where a man's own hairline would put hair.</summary>
        public static readonly Scalp Natural = new Scalp { Hairline = 0.215, Temple = 0.02, Sideburn = 0.5, Nape = 0.66, Density = 1, Crown = 0 };

        /// <summary>A crowd head's beard or moustache painted in his hair's colour over the area the shell of a man near by covers (<see cref="HairCards.BeardArea"/>).</summary>
        public static void PaintBeard(float[] colours, double[] uvs, string facialHair, Color32 hair)
        {
            double[] h = { hair.r / 255.0, hair.g / 255.0, hair.b / 255.0 };
            for (int index = 0; index < uvs.Length / 2; index++)
            {
                double cover = 0.75 * HairCards.BeardArea(uvs[index * 2] - 0.5, 1 - uvs[index * 2 + 1], facialHair);
                if (cover <= 0) continue;
                for (int channel = 0; channel < 3; channel++) colours[index * 3 + channel] += (float)((h[channel] - colours[index * 3 + channel]) * cover);
            }
        }

        /// <summary>
        /// (lane hair) A crowd head's shaved pate (the queue's front, the sakayaki, the kegul's band: what a man's own hairline would cover and his painted scalp
        /// does not) painted as stubble, the skin grey and cool under the hair's dark (<paramref name="colours"/> changed in place), not the photo's pale pate.
        /// </summary>
        public static void PaintShaved(float[] colours, double[] uvs, in Scalp scalp, Color32 hair)
        {
            int count = uvs.Length / 2;
            double[] h = { hair.r / 255.0, hair.g / 255.0, hair.b / 255.0 };
            double[] cool = { 0.9, 0.92, 0.97 };
            for (int index = 0; index < count; index++)
            {
                double u = uvs[index * 2], v = uvs[index * 2 + 1];
                double shaved = Math.Max(0, Cover(u, v, Natural) - Cover(u, v, scalp));
                if (shaved <= 0) continue;
                for (int channel = 0; channel < 3; channel++)
                {
                    double was = colours[index * 3 + channel];
                    double stubble = was * cool[channel] * 0.97;
                    stubble += (h[channel] - stubble) * 0.4;
                    colours[index * 3 + channel] = (float)(was + (stubble - was) * shaved);
                }
            }
        }
    }
}
