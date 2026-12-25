using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>What falls: nothing, rain or snow.</summary>
    public enum FallKind { None = 0, Rain = 1, Snow = 2, Ash = 3 }

    /// <summary>A place's weather as the effects draw it: what falls and how thick (0..1), the wind on it (m/s, Unity axes), and how much it thickens the men's fog.</summary>
    public struct WeatherPlan
    {
        public FallKind Fall;
        public float Share;
        /// <summary>The same uncut: a heavy snow is over 1, up to 3.</summary>
        public float Thick;
        public Vector3 Wind;
        public float FogGain;
        /// <summary>Drops or flakes in the air round the camera at this quality step.</summary>
        public int Count;
        /// <summary>
        /// The place's air as the cloth has it (wind.js placeWind: the unit way in the JS's x and z, m/s, how gusty 0..1): the fall gusts and turns by the one
        /// <see cref="Hacs.Viewer.ClothWind.WindNow"/> the cloth swings in, at the fight's time. Gust 0: a steady wind.
        /// </summary>
        public float AirX, AirZ, AirSpeed, Gust;
        /// <summary>By night: the flakes have only the snow's own light, not the day's.</summary>
        public bool Night;
        /// <summary>Cold enough that breath shows (<see cref="BreathFx"/>): snow falling or lying, or a winter place.</summary>
        public bool Cold;
    }

    /// <summary>
    /// The weather hooks (lane 5): a place's own weather (the page's ENV_WEATHER, with the place's over it: its <c>FallKind</c> and <c>FallShare</c>, its wind) to the
    /// rain or snow drawn round the camera and the fog gain. Per-place light stays the flagship lane's; this only says what falls. Pure: EditMode tests hold it.
    /// </summary>
    public static class WeatherRules
    {
        public static FallKind KindOf(string fallKind)
        {
            if (string.IsNullOrEmpty(fallKind)) return FallKind.None;
            switch (fallKind.Trim().ToLowerInvariant())
            {
                case "rain": case "showers": case "drizzle": return FallKind.Rain;
                case "snow": case "flurries": case "sleet": return FallKind.Snow;
                case "ash": case "cinders": return FallKind.Ash;   // (round 2: the Last Night's burning town, PY_NIGHT fallKind 'ash')
                default: return FallKind.None; // (dust and leaves are the other systems')
            }
        }

        /// <summary>
        /// The plan for a weather that drops <paramref name="fallKind"/> at <paramref name="fallShare"/> (null: all of it), the place's wind (the JS's x and z, z mirrored
        /// here, its speed a share of a breeze), at a quality step that keeps <paramref name="most"/> drops in the air at full fall.
        /// </summary>
        public static WeatherPlan Plan(string fallKind, double? fallShare, double windX, double windZ, double windSpeed, int most, double gust = 0)
        {
            FallKind kind = KindOf(fallKind);
            // (a heavy snow falls up to three times as thick as the common one)
            float thick = kind == FallKind.None ? 0f : Mathf.Clamp((float)(fallShare ?? 1.0), 0f, kind == FallKind.Snow ? 3f : 1f), share = Mathf.Min(1f, thick);
            var way = new Vector3((float)windX, 0f, -(float)windZ);
            if (way.sqrMagnitude > 1e-6f) way.Normalize();
            // (rain is barely pushed; snow drifts with the air)
            // (12-24: 0.45, it was 1.4: flakes at the open wind's full speed crossed the frame flat, four times as fast as they fell, and thinned to nothing
            // before the lens; near the ground among men they drift at a share of it)
            float push = kind == FallKind.Snow ? 0.45f : kind == FallKind.Ash ? 1.6f : 0.6f;
            var plan = new WeatherPlan
            {
                Fall = kind,
                Share = share, Thick = thick,
                Wind = way * Mathf.Clamp((float)windSpeed, 0f, 3f) * push,
                FogGain = kind == FallKind.Rain ? 1f + 0.8f * share : kind == FallKind.Snow ? 1f + 1.2f * share : kind == FallKind.Ash ? 1f + 0.4f * share : 1f,
                Count = Mathf.RoundToInt(most * thick * (kind == FallKind.Snow ? 0.6f : kind == FallKind.Ash ? 0.3f : 1f)),
                AirX = (float)windX, AirZ = (float)windZ, AirSpeed = (float)windSpeed, Gust = (float)gust,
            };
            return plan;
        }

        /// <summary>The fall's speed (m/s), the drops' or flakes' size (m) and their life in the box round the camera (s).</summary>
        public static (float speed, float size, float life) Body(FallKind kind) =>
            kind == FallKind.Rain ? (8.5f, 0.018f, 1.7f) : kind == FallKind.Snow ? (1.1f, 0.016f, 13f) : kind == FallKind.Ash ? (0.6f, 0.03f, 18f) : (0f, 0f, 0f);

        /// <summary>
        /// The fall's wind at the fight's <paramref name="seconds"/>: the plan's mean wind swelled and turned as the cloth's air is (ClothWind.WindNow over the same
        /// place's base and the same clock), so a gust that lifts a skirt drives the snow with it. A plan with no gust keeps its mean.
        /// </summary>
        public static Vector3 WindAt(in WeatherPlan plan, double seconds)
        {
            if (plan.Gust <= 0f || plan.AirSpeed <= 1e-3f) return plan.Wind;
            var air = new global::Hacs.Viewer.PlaceWindBase { X = plan.AirX, Z = plan.AirZ, Speed = plan.AirSpeed, Gust = plan.Gust };
            global::Hacs.Viewer.ClothWind.WindNow(air, seconds, out double x, out double z, out double speed);
            if (speed <= 1e-6) return Vector3.zero;
            // (the mean's length is the plan's own, clamped and pushed by the kind: the swell is the share of the air's mean it blows at now)
            float mean = plan.Wind.magnitude, swell = (float)(speed / plan.AirSpeed);
            return new Vector3((float)(x / speed), 0f, -(float)(z / speed)) * (mean * swell);
        }
    }
}
