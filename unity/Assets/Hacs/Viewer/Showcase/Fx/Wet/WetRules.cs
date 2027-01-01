using System;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// How wet one man is, by cause: from above (rain), from below up to a line (water he stood in), and from lying on wet ground. Drawing only: nothing of the
    /// simulation reads it (its own cold and wet powder are its own).
    /// </summary>
    public struct WetMan
    {
        /// <summary>Rain's soak, 0..1: under 0.3 only what faces the sky is wet (head, shoulders), at 1 he is wet through.</summary>
        public float Top;
        /// <summary>How high over his soles water has stood on him (m): the wet line. It stays where it was while what is under it dries.</summary>
        public float Line;
        /// <summary>How wet he is under the line, 0..1.</summary>
        public float Low;
        /// <summary>How far the line has crept up by the cloth's wicking since he left the water (m; no further than <see cref="WetRules.Wick"/>).</summary>
        public float Wicked;
        /// <summary>Wet and dirt from lying on wet ground, mud or snow, 0..1.</summary>
        public float Lain;
        /// <summary>Water still running off him, 0..1: full as he leaves the water or stands in heavy rain, gone in <see cref="WetRules.DripSeconds"/>.</summary>
        public float Drip;
        /// <summary>The most of the above: what his cloth weighs by (ClothSwing.Wet).</summary>
        public float Most => Math.Max(Math.Max(Top, Lain), Low * Math.Min(1f, Line / 0.9f));
    }

    /// <summary>
    /// The rules of getting wet and drying (the numbers from the reference set materials/wet-clothing, its NOTES.md): rain soaks by minutes, water at once, a
    /// wet line creeps up a few centimetres by the cloth's wicking, everything dries slowly and faster by a fire or in wind.
    /// </summary>
    public static class WetRules
    {
        /// <summary>Seconds of the heaviest rain (1) that wet a man through from dry; a drizzle (0.2) takes five times as long.</summary>
        public const float SoakSeconds = 150f;
        /// <summary>Seconds a soaked man takes to dry in still mild air, as the eye has it (cloth pales long before it is dry to the hand).</summary>
        public const float DrySeconds = 1500f;
        /// <summary>How many times faster he dries at a fire's edge (heat 1), and in a full wind.</summary>
        public const float FireDries = 8f, WindDries = 2f;
        /// <summary>Cloth draws water up from the wet line: this far (m), in this many seconds.</summary>
        public const float Wick = 0.07f, WickSeconds = 90f;
        /// <summary>Seconds water runs off a man who has left it.</summary>
        public const float DripSeconds = 25f;
        /// <summary>Seconds lying in mud or a puddle that smear him fully.</summary>
        public const float LieSeconds = 4f;
        /// <summary>A splash wets this far above the water's level (m) at a walk, and more by his speed (m a m/s).</summary>
        public const float SplashUp = 0.06f, SplashBySpeed = 0.08f;

        /// <summary>
        /// A step of <paramref name="dt"/> seconds. <paramref name="rain"/>: the rain falling on him now, 0..1 (0 under a roof). <paramref name="depth"/>: the water
        /// over his soles (m, 0 on dry ground). <paramref name="speed"/>: his speed over the ground (m/s). <paramref name="lying"/>: he is down, on ground
        /// <paramref name="groundWet"/> wet (0..1: mud, a puddle, melting snow). <paramref name="heat"/>: a fire's warmth on him, 0..1. <paramref name="wind"/>: 0..1.
        /// </summary>
        public static void Step(ref WetMan m, float dt, float rain, float depth, float speed, bool lying, float groundWet, float heat, float wind)
        {
            if (!(dt > 0f)) return;
            dt = Math.Min(dt, 5f);
            rain = Clamp01(rain); groundWet = Clamp01(groundWet); heat = Clamp01(heat); wind = Clamp01(wind);
            // drying: slow, faster by a fire and in wind, none while rain falls on him or water stands on him
            float dry = dt / DrySeconds * (1f + (FireDries - 1f) * heat) * (1f + (WindDries - 1f) * wind);
            if (rain > 0f) m.Top = Math.Min(1f, m.Top + dt * rain / SoakSeconds);
            else m.Top = Math.Max(0f, m.Top - dry);
            if (depth > 0.01f)
            {
                // water: at once, to its level and a splash over it; a man lying in it is under
                float reach = depth + SplashUp + SplashBySpeed * Math.Max(0f, speed);
                if (lying) reach = Math.Max(reach, 2f);
                // (a line still wet from before is only raised; a dried one is forgotten)
                m.Line = m.Low > 0.05f ? Math.Max(m.Line, reach) : reach;
                m.Low = 1f;
                m.Wicked = 0f;
                m.Drip = Math.Max(m.Drip, Clamp01(depth / 0.5f));
            }
            else
            {
                if (m.Low > 0f)
                {
                    // out of it: the line creeps up as the cloth draws water, while it is still full of it
                    if (m.Low > 0.6f && m.Wicked < Wick)
                    {
                        float up = Math.Min(Wick - m.Wicked, Wick * dt / WickSeconds);
                        m.Line += up;
                        m.Wicked += up;
                    }
                    m.Low = Math.Max(0f, m.Low - dry);
                    if (m.Low <= 0f) { m.Line = 0f; m.Wicked = 0f; }
                }
                m.Drip = Math.Max(0f, m.Drip - dt / DripSeconds);
            }
            if (rain > 0.5f && m.Top > 0.8f) m.Drip = Math.Max(m.Drip, (rain - 0.5f) * 0.6f);
            if (lying && groundWet > 0f) m.Lain = Math.Min(1f, Math.Max(m.Lain, Math.Min(groundWet, m.Lain + dt * groundWet / LieSeconds)));
            else m.Lain = Math.Max(0f, m.Lain - dry * 0.5f);
        }

        /// <summary>The drops a wet man sheds a second (hems, elbows, beard), at a quality's particle share.</summary>
        public static float DripsASecond(in WetMan m, float particles) => m.Drip <= 0.02f ? 0f : (2f + 22f * m.Drip * m.Drip) * Math.Max(0.25f, Math.Min(1f, particles));

        /// <summary>What water does round a leg moving through it.</summary>
        public struct Wade
        {
            /// <summary>The bow wave's height at the leg's front (m) and the wake's half angle's tangent (Kelvin's, about 0.35) scaled by how much of one there is.</summary>
            public float Bow, Wake;
            /// <summary>Rings a second from a leg standing or stepping, and their size (m).</summary>
            public float Rings, RingSize;
            /// <summary>Drops thrown a second and their speed (m/s): none at a walk in deep water (it drags), most running through the shallows.</summary>
            public float Drops, DropSpeed;
            /// <summary>Foam's share, 0..1: white water from a run or from the knees up.</summary>
            public float Foam;
        }

        /// <summary>
        /// A leg in water <paramref name="depth"/> deep (m) moving at <paramref name="speed"/> (m/s), of a man and kit weighing <paramref name="mass"/> kg. By the
        /// depth's Froude number (speed over the square root of g times depth): under 0.4 rings and a faint wake, to 1 a bow wave that climbs the shin, over 1 the
        /// water is thrown (ankle deep at a run: sheets of spray; thigh deep nobody reaches it, and the water piles and foams instead).
        /// </summary>
        public static Wade WadeOf(float depth, float speed, float mass = 80f)
        {
            var w = new Wade();
            if (depth <= 0.005f) return w;
            speed = Math.Max(0f, speed);
            float froude = speed / (float)Math.Sqrt(9.81f * depth);
            float heavy = (float)Math.Sqrt(Math.Max(40f, mass) / 80f);
            // the water climbs the leg's front by the speed's head (v squared over 2 g), no higher than the depth again
            w.Bow = Math.Min(depth, speed * speed / (2f * 9.81f)) * heavy;
            w.Wake = Clamp01(froude / 0.6f) * Clamp01(depth / 0.15f);
            w.Rings = speed < 0.3f ? 0.7f : Math.Min(4f, 1.2f + speed);
            w.RingSize = (0.35f + 1.2f * Math.Min(depth, 0.6f)) * heavy;
            float thrown = Clamp01((froude - 0.7f) / 0.8f);
            w.Drops = thrown * (18f + 30f * Clamp01(speed / 5f)) * heavy;
            w.DropSpeed = 0.6f * speed + 0.8f;
            w.Foam = Clamp01(Math.Max(thrown, Clamp01((depth - 0.35f) / 0.4f) * Clamp01(speed / 1.2f)));
            return w;
        }

        /// <summary>A wet foot's print on dry ground: how strong (0..1) the n-th step out of the water is (the sole's water is gone in some twelve steps; more from a soaked man).</summary>
        public static float PrintOf(int step, float drip) => Clamp01((1f - step / (8f + 10f * Clamp01(drip))) * (0.6f + 0.4f * Clamp01(drip)));

        /// <summary>Seconds a wet print lasts on stone in dry air (under rain it is lost in the wet ground at once).</summary>
        public const float PrintSeconds = 90f;

        private static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
    }
}
