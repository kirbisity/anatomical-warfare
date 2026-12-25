// The sounds of a story that the game has no recording of, made by the game itself as samples (one channel, -1 to 1), the same every time: a small cast bell, a man snoring, a slab
// of stone dragged on stone. The screen plays them as it plays the recorded takes. Nothing here knows where or when.
using System;

namespace Hacs.Story
{
    public static class StoryTones
    {
        /// <summary>Samples a second.</summary>
        public const int Rate = 24000;

        // The partials of a small church bell, each: its pitch to the bell's prime, how loud, and how long it takes to die by 60 dB (s). The hum an octave under, the minor third (the
        // tierce) that makes a bell sound as one, the nominal an octave over; the high ones are gone in a second, the hum is what is left over the water.
        private static double[][] Partials() => new[]
        {
            new[] { 0.5, 0.5, 9 }, new[] { 1, 0.6, 6 }, new[] { 1.183, 0.8, 4.5 }, new[] { 1.506, 0.35, 3 }, new[] { 2, 1, 2.8 },
            new[] { 2.514, 0.4, 1.6 }, new[] { 2.662, 0.35, 1.5 }, new[] { 3.011, 0.5, 1.2 }, new[] { 4.166, 0.35, 0.8 }, new[] { 5.433, 0.25, 0.5 },
        };

        /// <summary>One stroke of a bell whose prime is `hertz`.</summary>
        public static float[] Bell(double hertz = 620, double seconds = 7)
        {
            var y = new double[(int)(seconds * Rate)];
            var noise = new Noise(5);
            foreach (double[] partial in Partials())
                for (int twin = 0; twin < 2; twin++)
                {
                    // (no bell is quite round: each partial is two, a hair apart, and beats)
                    double pitch = hertz * partial[0] * (1 + (twin == 0 ? -1 : 1) * 0.0009), fall = Math.Log(1000) / partial[2], loud = partial[1] * (twin == 0 ? 0.6 : 0.4);
                    for (int i = 0; i < y.Length; i++)
                    {
                        double t = (double)i / Rate;
                        y[i] += loud * Math.Exp(-fall * t) * Math.Sin(2 * Math.PI * pitch * t);
                    }
                }
            // the clapper's knock
            for (int i = 0; i < Rate / 60; i++) y[i] += noise.Next() * 1.2 * Math.Exp(-i / (Rate * 0.003));
            return Out(y, 0.004, 0.4);
        }

        /// <summary>One breath of a man asleep on his back: in, his palate fluttering; a rest; out, softly. `man` makes each his own.</summary>
        public static float[] Snore(int man)
        {
            var noise = new Noise((uint)(100 + man));
            double low = 25 + 3 * (man % 4), inFor = 1.35 + 0.12 * (man % 3), rest = 0.35, outFor = 1.4;
            double[] y = new double[(int)((inFor + rest + outFor) * Rate)], pulse = new double[y.Length];
            // the flutter: a puff at each closing, never two the same
            double at = 0;
            while (at < inFor)
            {
                int i = (int)(at * Rate), wide = Rate / 220;
                double swell = Math.Pow(Math.Sin(Math.PI * Math.Min(1, at / inFor)), 0.7);
                for (int k = 0; k < wide && i + k < pulse.Length; k++) pulse[i + k] += swell * (0.8 + 0.4 * noise.Unit()) * (1 - (double)k / wide);
                at += (1 + 0.16 * (noise.Unit() - 0.5)) / (low + 9 * at / inFor);
            }
            int drawn = (int)(inFor * Rate);
            for (int i = 0; i < drawn; i++) pulse[i] += noise.Next() * 0.05 * Math.Sin(Math.PI * i / drawn);
            // the throat and the nose it goes through
            Ring(pulse, y, 230 + 20 * (man % 3), 90, 1);
            Ring(pulse, y, 560, 160, 0.55);
            Ring(pulse, y, 1150, 260, 0.25);
            double most = 1e-9;
            for (int i = 0; i < y.Length; i++) most = Math.Max(most, Math.Abs(y[i]));
            // the breath let go: air, dull
            double held = 0, a = 1 - Math.Exp(-2 * Math.PI * 650 / Rate);
            int from = (int)((inFor + rest) * Rate);
            for (int i = from; i < y.Length; i++)
            {
                held += a * (noise.Next() - held);
                y[i] += held * most * 1.1 * Math.Sin(Math.PI * Math.Pow((double)(i - from) / (y.Length - from), 0.6));
            }
            return Out(y, 0.02, 0.1);
        }

        /// <summary>A slab dragged on stone: it sticks and gives, over a low rumble, and comes to rest.</summary>
        public static float[] Slab(double seconds = 2.4)
        {
            var noise = new Noise(9);
            double[] dry = new double[(int)(seconds * Rate)], y = new double[dry.Length];
            double grip = 0, want = 0.5;
            int turn = 0;
            for (int i = 0; i < dry.Length; i++)
            {
                if (i >= turn) { turn = i + (int)(Rate * (0.03 + 0.07 * noise.Unit())); want = 0.15 + 0.85 * noise.Unit(); }
                grip += (want - grip) * 0.004;
                double u = (double)i / dry.Length, whole = Math.Min(1, u / 0.08) * Math.Min(1, (1 - u) / 0.15);
                dry[i] = noise.Next() * grip * whole;
            }
            Ring(dry, y, 95, 60, 1.6);
            Ring(dry, y, 260, 160, 1);
            Ring(dry, y, 640, 420, 0.8);
            Ring(dry, y, 1500, 1200, 0.35);
            return Out(y, 0.02, 0.15);
        }

        /// <summary>One beat of a heart as one hears one's own: two dull knocks, the second softer.</summary>
        public static float[] Heart()
        {
            var y = new double[(int)(0.7 * Rate)];
            foreach (double[] knock in new[] { new[] { 0.02, 1, 52 }, new[] { 0.3, 0.62, 64 } })
                for (int i = (int)(knock[0] * Rate); i < y.Length; i++)
                {
                    double t = (double)i / Rate - knock[0];
                    y[i] += knock[1] * Math.Min(1, t / 0.012) * Math.Exp(-t / 0.055) * Math.Sin(2 * Math.PI * knock[2] * t);
                }
            return Out(y, 0.005, 0.1);
        }

        /// <summary>Coals ticking for some seconds: small dry cracks, some alone, some in a run, and once a little fall of ash.</summary>
        public static float[] Embers(double seconds = 4)
        {
            var noise = new Noise(21);
            double[] dry = new double[(int)(seconds * Rate)], y = new double[dry.Length];
            double at = 0.1;
            while (at < seconds - 0.4)
            {
                int run = noise.Unit() < 0.3 ? 4 : 1;
                for (int k = 0; k < run && at < seconds - 0.4; k++)
                {
                    int i = (int)(at * Rate), wide = (int)(Rate * (0.0006 + 0.0016 * noise.Unit()));
                    double loud = 0.25 + 0.75 * noise.Unit() * noise.Unit();
                    for (int n = 0; n < wide; n++) dry[i + n] += noise.Next() * loud;
                    at += 0.02 + 0.07 * noise.Unit();
                }
                at += 0.12 + 0.75 * noise.Unit();
            }
            int fall = (int)(0.62 * dry.Length), long_ = (int)(0.5 * Rate);
            for (int n = 0; n < long_ && fall + n < dry.Length; n++) dry[fall + n] += noise.Next() * 0.05 * Math.Sin(Math.PI * n / long_);
            Ring(dry, y, 2600, 1500, 1);
            Ring(dry, y, 5200, 2600, 0.7);
            Ring(dry, y, 900, 500, 0.4);
            return Out(y, 0.01, 0.1);
        }

        /// <summary>A straw mat drawn up and let fall: a long rustle, and a flat soft clap.</summary>
        public static float[] Mats()
        {
            var noise = new Noise(33);
            double[] dry = new double[(int)(1.5 * Rate)], y = new double[dry.Length];
            for (int i = 0; i < dry.Length; i++)
            {
                double t = (double)i / Rate, drawn = t < 0.75 ? Math.Pow(Math.Sin(Math.PI * t / 0.75), 0.8) * (0.55 + 0.45 * Math.Abs(Math.Sin(2 * Math.PI * 7.3 * t))) : 0;
                dry[i] = noise.Next() * (drawn * 0.6 * (noise.Unit() < 0.5 ? 1 : 0.3) + (t >= 0.95 ? 1.3 * Math.Exp(-(t - 0.95) / 0.05) : 0));
            }
            Ring(dry, y, 1700, 1400, 1);
            Ring(dry, y, 3600, 2400, 0.7);
            Ring(dry, y, 320, 260, 0.6);
            return Out(y, 0.02, 0.15);
        }

        /// <summary>Torn window paper in a gust: it flutters, quicker as the wind rises, and slaps its frame a few times.</summary>
        public static float[] Paper(double seconds = 2.2)
        {
            var noise = new Noise(57);
            double[] dry = new double[(int)(seconds * Rate)], y = new double[dry.Length];
            double beat = 0;
            for (int i = 0; i < dry.Length; i++)
            {
                double t = (double)i / Rate, blow = Math.Pow(Math.Sin(Math.PI * t / seconds), 1.5);
                beat += (11 + 13 * blow + 3 * Math.Sin(2 * Math.PI * 1.7 * t)) / Rate;
                double at = beat - Math.Floor(beat);
                dry[i] = noise.Next() * blow * (0.12 + 0.9 * Math.Exp(-at * 9));
            }
            Ring(dry, y, 1900, 1700, 1);
            Ring(dry, y, 4200, 3000, 0.6);
            Ring(dry, y, 240, 160, 0.5);
            return Out(y, 0.03, 0.25);
        }

        /// <summary>Snow off a roof: it slides, hissing, and is a soft weight on the ground.</summary>
        public static float[] Snowfall()
        {
            var noise = new Noise(45);
            double[] dry = new double[(int)(2 * Rate)], y = new double[dry.Length];
            for (int i = 0; i < dry.Length; i++)
            {
                double t = (double)i / Rate;
                dry[i] = noise.Next() * (t < 1.1 ? 0.35 * Math.Pow(t / 1.1, 1.6) : 1.1 * Math.Exp(-(t - 1.1) / 0.11));
            }
            Ring(dry, y, 110, 90, 1.5);
            Ring(dry, y, 420, 380, 0.7);
            Ring(dry, y, 2400, 2200, 0.35);
            return Out(y, 0.05, 0.3);
        }

        /// <summary>
        /// A man saying a few low words that nobody could write down: a throat, a mouth that opens and shuts four or five times a second, the voice falling at the end. A stand-in until
        /// men have been recorded; behind a wall it may pass.
        /// </summary>
        public static float[] Talk(int man)
        {
            var noise = new Noise((uint)(300 + man));
            int said = 4 + man % 3;
            double pitch = 96 + 11 * (man % 4), long_ = 0;
            var parts = new double[said][];
            for (int k = 0; k < said; k++)
            {
                double lasts = 0.13 + 0.12 * noise.Unit(), rest = k == 1 && man % 2 == 0 ? 0.22 : 0.03 + 0.04 * noise.Unit();
                parts[k] = new[] { long_, lasts, 330 + 380 * noise.Unit(), 850 + 900 * noise.Unit(), 0.6 + 0.4 * noise.Unit() };
                long_ += lasts + rest;
            }
            double[] y = new double[(int)((long_ + 0.15) * Rate)];
            for (int k = 0; k < said; k++)
            {
                double[] part = parts[k], throat = new double[y.Length];
                double at = part[0];
                while (at < part[0] + part[1])
                {
                    double u = (at - part[0]) / part[1], swell = Math.Sin(Math.PI * Math.Pow(u, 0.7)) * part[4];
                    int i = (int)(at * Rate), wide = Rate / 320;
                    for (int n = 0; n < wide && i + n < y.Length; n++) throat[i + n] += swell * (1 - (double)n / wide);
                    at += (1 + 0.02 * noise.Next()) / (pitch * (1.12 - 0.24 * (part[0] + u * part[1]) / long_) * (1 + 0.05 * Math.Sin(6 * at)));
                }
                for (int n = (int)(part[0] * Rate); n < (int)((part[0] + part[1]) * Rate) && n < y.Length; n++) throat[n] += noise.Next() * 0.02;
                Ring(throat, y, part[2], 90, 1);
                Ring(throat, y, part[3], 130, 0.45);
                Ring(throat, y, 2450, 220, 0.16);
            }
            return Out(y, 0.01, 0.08);
        }

        /// <summary>A dog a long way off: two or three barks and nothing more. A stand-in.</summary>
        public static float[] Dog()
        {
            var noise = new Noise(77);
            var y = new double[(int)(2.2 * Rate)];
            foreach (double at in new[] { 0.05, 0.62, 1.4 })
            {
                var throat = new double[y.Length];
                double t = 0;
                while (t < 0.16)
                {
                    int i = (int)((at + t) * Rate), wide = Rate / 900;
                    double swell = Math.Sin(Math.PI * Math.Pow(t / 0.16, 0.5));
                    for (int n = 0; n < wide && i + n < y.Length; n++) throat[i + n] += swell * (1 - (double)n / wide) + noise.Next() * 0.15 * swell;
                    t += 1 / (430 - 900 * t);
                }
                Ring(throat, y, 780, 260, 1);
                Ring(throat, y, 1500, 420, 0.6);
            }
            return Out(y, 0.01, 0.2);
        }

        // A resonance laid over what is there: `source` through a band round `hertz`, `wide` Hz.
        private static void Ring(double[] source, double[] into, double hertz, double wide, double loud)
        {
            double r = Math.Exp(-Math.PI * wide / Rate), turn = 2 * Math.PI * hertz / Rate, a1 = 2 * r * Math.Cos(turn), a2 = -r * r, one = 0, two = 0, before = 0, gain = (1 - r) * loud * 2;
            for (int i = 0; i < source.Length; i++)
            {
                // (the difference taken: nothing at 0 Hz)
                double now = gain * (source[i] - before) + a1 * one + a2 * two;
                before = source[i];
                two = one;
                one = now;
                into[i] += now / Math.Max(0.02, Math.Sin(turn));
            }
        }

        // The loudest at 0.9, a short rise and a fall to nothing, so that no end clicks.
        private static float[] Out(double[] y, double rise, double fall)
        {
            double most = 1e-9;
            for (int i = 0; i < y.Length; i++) most = Math.Max(most, Math.Abs(y[i]));
            var samples = new float[y.Length];
            for (int i = 0; i < y.Length; i++)
            {
                double edge = Math.Min(1, Math.Min(i / (rise * Rate), (y.Length - 1 - i) / (fall * Rate)));
                samples[i] = (float)(y[i] / most * 0.9 * edge);
            }
            return samples;
        }

        private sealed class Noise
        {
            private uint _s;
            public Noise(uint seed) { _s = unchecked(seed * 2654435761u + 1); }
            public double Unit() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s / 4294967296.0; }
            public double Next() => Unit() * 2 - 1;
        }
    }
}
