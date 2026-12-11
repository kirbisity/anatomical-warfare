using System;

namespace Hacs.Menu
{
    /// <summary>One poster's look at a moment: opacity, and the drift's scale and translation (percent of the poster's own size, applied before the scale).</summary>
    public readonly struct SlideState
    {
        public SlideState(float alpha, float scale, float x, float y)
        {
            Alpha = alpha;
            Scale = scale;
            X = x;
            Y = y;
        }

        public float Alpha { get; }
        public float Scale { get; }
        public float X { get; }
        public float Y { get; }
    }

    /// <summary>
    /// The backdrop's motion (menubackdrop.js + boxer.css .mb-slide): the poster's opacity transition (Fade, ease-in-out) and its
    /// drift (Drift, linear, from scale 1.08 to 1.2 across one of four ways, held at the end). Pure functions of time, so a frame
    /// can be asked for at any moment.
    /// </summary>
    public static class BackdropTimeline
    {
        // [x0, y0, x1, y1] in percent, chosen by turn % 4 (menubackdrop.js `ways`).
        private static readonly float[][] Ways =
        {
            new[] { -2f, -1f, 3f, 1f }, new[] { 2f, 1f, -3f, -1f }, new[] { -3f, 1f, 2f, -1f }, new[] { 3f, -1f, -2f, 1f },
        };

        private const float ScaleFrom = 1.08f, ScaleTo = 1.2f;

        /// <summary>
        /// The look of the poster shown at `turn` (1 for the first poster, as the source counts), `age` seconds after it was put
        /// in front. `sinceNext` is how long ago the next poster was put in front, or negative while this one is still the front.
        /// The fade-out starts from full, as the fade-in has finished by then whenever Hold is not shorter than Fade.
        /// </summary>
        public static SlideState Slide(int turn, float age, float sinceNext, BackdropPace pace)
        {
            float alpha = age <= 0 ? 0 : EaseInOut(age / pace.Fade);
            if (sinceNext >= 0) alpha *= 1 - EaseInOut(sinceNext / pace.Fade);
            float[] way = Ways[turn % Ways.Length];
            float drift = Math.Min(1f, Math.Max(0f, age / pace.Drift));
            return new SlideState(alpha, Lerp(ScaleFrom, ScaleTo, drift), Lerp(way[0], way[2], drift), Lerp(way[1], way[3], drift));
        }

        /// <summary>
        /// A poster when motion is reduced (prefers-reduced-motion: `transition: none; animation: none`): in full at once while it is in front, gone at once when
        /// the next is, at the resting scale 1.1 (`transform: var(--kb-from, scale(1.1))`: no drift's variable is set), not moved.
        /// </summary>
        public static SlideState Still(float age, float sinceNext) =>
            new SlideState(age <= 0 || sinceNext >= 0 ? 0f : 1f, 1.1f, 0f, 0f);

        /// <summary>CSS `ease-in-out`, cubic-bezier(0.42, 0, 0.58, 1), of a time fraction (clamped to 0..1).</summary>
        public static float EaseInOut(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            // find the bezier parameter whose x is t (x is monotonic), then read y
            float lo = 0f, hi = 1f, u = t;
            for (int i = 0; i < 30; i++)
            {
                u = (lo + hi) / 2f;
                if (Bezier(u, 0.42f, 0.58f) < t) lo = u; else hi = u;
            }
            return Bezier(u, 0f, 1f);
        }

        // One coordinate of cubic-bezier(0, p1, p2, 1) at parameter u.
        private static float Bezier(float u, float p1, float p2)
        {
            float v = 1f - u;
            return 3f * v * v * u * p1 + 3f * v * u * u * p2 + u * u * u;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
