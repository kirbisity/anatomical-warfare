using System;

namespace Hacs.Menu
{
    /// <summary>
    /// The replay camera that goes with two men at once: it looks across the line between them, so neither hides the other, turns slowly as that line turns, and stays on its own side of
    /// them: two who change places do not take it round with them. The fight is known whole, so every motion is evened with what comes after as well as before, and never lags. Made once
    /// from their places, frame by frame; metres, the way in radians from x toward z. Plain, so its rules are tested without a scene.
    /// </summary>
    public sealed class PairFollow
    {
        /// <summary>How long the middle and the line are evened over (s, a bell's half width), and the fastest it turns (rad/s).</summary>
        public const double EvenMiddle = 0.7, EvenLine = 1.4, TurnMost = 0.35;
        /// <summary>Nearer than this the line between them says little of where to look from (m).</summary>
        public const double Near = 1.5;

        private readonly double[] _x, _z, _way, _apart;
        private readonly double _seconds;

        public PairFollow(double[] redX, double[] redZ, double[] blueX, double[] blueZ, double seconds)
        {
            int n = redX.Length;
            _seconds = seconds;
            _x = new double[n]; _z = new double[n]; _way = new double[n]; _apart = new double[n];
            double[] cos = new double[n], sin = new double[n];
            for (int i = 0; i < n; i++)
            {
                double dx = blueX[i] - redX[i], dz = blueZ[i] - redZ[i];
                _x[i] = (redX[i] + blueX[i]) / 2;
                _z[i] = (redZ[i] + blueZ[i]) / 2;
                _apart[i] = Math.Sqrt(dx * dx + dz * dz);
                // (a line has no front: its angle doubled is the same whichever of them stands at which end)
                double twice = 2 * Math.Atan2(dz, dx), weight = Math.Min(1, _apart[i] * _apart[i] / (Near * Near)) + 1e-6;
                cos[i] = Math.Cos(twice) * weight;
                sin[i] = Math.Sin(twice) * weight;
            }
            _x = Evened(_x, EvenMiddle / seconds);
            _z = Evened(_z, EvenMiddle / seconds);
            _apart = Evened(_apart, EvenLine / seconds);
            cos = Evened(cos, EvenLine / seconds);
            sin = Evened(sin, EvenLine / seconds);
            double at = n > 0 ? Math.Atan2(blueZ[0] - redZ[0], blueX[0] - redX[0]) : 0;
            for (int i = 0; i < n; i++)
            {
                double line = Math.Atan2(sin[i], cos[i]) / 2, off = (line - at) % Math.PI;
                if (off > Math.PI / 2) off -= Math.PI;
                if (off < -Math.PI / 2) off += Math.PI;
                double most = TurnMost * seconds;
                at += Math.Max(-most, Math.Min(most, off));
                _way[i] = at;
            }
            _way = Evened(_way, EvenMiddle / seconds);
        }

        /// <summary>At a moment: the middle between them, the way ahead (across which it looks), and how far apart they are.</summary>
        public void At(double t, out double x, out double z, out double way, out double apart)
        {
            double at = Math.Max(0, Math.Min(_x.Length - 1, t / _seconds));
            int i = (int)at, j = Math.Min(_x.Length - 1, i + 1);
            double u = at - i;
            x = _x[i] + (_x[j] - _x[i]) * u;
            z = _z[i] + (_z[j] - _z[i]) * u;
            way = _way[i] + (_way[j] - _way[i]) * u;
            apart = _apart[i] + (_apart[j] - _apart[i]) * u;
        }

        /// <summary>How many times farther than asked it stands, for both to be in the picture.</summary>
        public static double Back(double apart) => Math.Max(1, (apart + 1.6) / 4.8);

        // Each value the bell-weighted mean of those about it (its ends held).
        private static double[] Evened(double[] from, double width)
        {
            int half = Math.Max(1, (int)Math.Ceiling(width * 2.5));
            var weight = new double[half + 1];
            for (int k = 0; k <= half; k++) weight[k] = Math.Exp(-0.5 * k * k / (width * width));
            var to = new double[from.Length];
            for (int i = 0; i < from.Length; i++)
            {
                double sum = 0, all = 0;
                for (int k = -half; k <= half; k++)
                {
                    double w = weight[Math.Abs(k)];
                    sum += from[Math.Max(0, Math.Min(from.Length - 1, i + k))] * w;
                    all += w;
                }
                to[i] = sum / all;
            }
            return to;
        }
    }
}
