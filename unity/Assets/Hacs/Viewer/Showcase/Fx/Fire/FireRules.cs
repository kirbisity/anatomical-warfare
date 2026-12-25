using System;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>A fire's cost at one quality step: its flame, embers and smoke a second (each torch), and how many of its lights cast shadows.</summary>
    public struct FireSpec
    {
        public LookQuality Quality;
        public float Flames, Embers, Smoke;
        /// <summary>How many torches' lights cast shadows (the nearest first); their kind.</summary>
        public int ShadowedLights;
        public LightShadows Shadows;
        public float LightRange;
    }

    /// <summary>
    /// Fire's rules (lane 5, round 2): the three steps, the torch's flicker (a sum of a few unrelated waves, the fight's time, so a still is the same
    /// each run), where torches stand when a night place has none of its own, and how strong their light is as the night's key.
    /// </summary>
    public static class FireRules
    {
        /// <summary>The torch's light at its mean flicker (the night look's 9, the key light of a night with a low moon).</summary>
        public const float TorchIntensity = 9f;

        /// <summary>
        /// A place's fire point (U-PLACEFX, FX5) as a blaze: where its flame stands (a brazier's bowl 0.9 m over its foot, a torch's head 0.3 m over its bracket)
        /// and its size in torches (a rest brazier 2, a brazier 1.4, a torch 0.8, a dim one 0.55).
        /// </summary>
        public static (Vector3 At, float Size) BlazeOf(Hacs.Sim.Engine.FirePointView p)
        {
            bool brazier = p.Kind == "brazier";
            float size = brazier ? (p.Rest ? 2f : 1.4f) : (p.Dim ? 0.55f : 0.8f);
            return (new Vector3((float)p.X, (float)p.Y + (brazier ? 0.9f : 0.3f), (float)p.Z), size);
        }
        /// <summary>How many torches a night place stands round the fight when its look names none.</summary>
        public const int NightTorches = 4;

        public static FireSpec For(LookQuality q)
        {
            switch (q)
            {
                case LookQuality.Low: return new FireSpec { Quality = q, Flames = 22, Embers = 1.5f, Smoke = 0, ShadowedLights = 0, Shadows = LightShadows.None, LightRange = 13f };
                case LookQuality.Medium: return new FireSpec { Quality = q, Flames = 40, Embers = 4, Smoke = 2, ShadowedLights = 2, Shadows = LightShadows.Hard, LightRange = 15f };
                default: return new FireSpec { Quality = q, Flames = 64, Embers = 8, Smoke = 4, ShadowedLights = 4, Shadows = LightShadows.Soft, LightRange = 16f };
            }
        }

        /// <summary>The flicker at <paramref name="seconds"/> for torch <paramref name="seed"/>: about 1, between 0.72 and 1.12; the slow sway, the lick, the gutter.</summary>
        public static float Flicker(double seconds, int seed)
        {
            double t = seconds + seed * 1.713;
            double slow = Math.Sin(t * 2.3 + seed) * 0.05 + Math.Sin(t * 3.7 + seed * 2.1) * 0.04;
            double lick = Math.Sin(t * 11.0 + seed * 0.7) * 0.035 + Math.Sin(t * 17.3 + seed * 1.3) * 0.025 + Math.Sin(t * 23.9) * 0.015;
            double gutter = Math.Max(0.0, Math.Sin(t * 0.9 + seed * 2.9)) ;
            gutter = gutter * gutter * gutter * gutter * 0.08;
            return Mathf.Clamp((float)(0.98 + slow + lick - gutter), 0.72f, 1.12f);
        }

        /// <summary>How many torches stand round the fight: the look's own, else <see cref="NightTorches"/> at a place whose look says night.</summary>
        public static int TorchesFor(int lookTorches, bool night) => Mathf.Min(TorchLimit, lookTorches > 0 ? lookTorches : night ? NightTorches : 0);

        /// <summary>
        /// The most a flame's light may burn (its intensity) for the eye there: the ground straight under it, <paramref name="height"/> m below, <paramref name="white"/> its share of the
        /// light thrown back (<see cref="GroundWhite"/>), stays under white at <paramref name="exposure"/> (stops), its strongest channel (<paramref name="strongest"/>, linear) no more than <see cref="GroundMost"/>, so the pool of a torch is the flame's own warm
        /// colour and not a white hole. A torch asked for more burnt the snow and every pale robe beside it to paper at Pyongyang's night.
        /// </summary>
        public static float FlameMost(float exposure, float height, float strongest, float white) =>
            GroundMost / white * Mathf.Pow(2f, -exposure) * Mathf.Max(height, FlameSize) * Mathf.Max(height, FlameSize) / Mathf.Max(strongest, 0.05f);
        /// <summary>The most of the ground's strongest channel after the exposure, and a flame's size (m, FlameLights.hlsl's: no square of the way inside it).</summary>
        public static float GroundMost = 0.75f;
        public const float FlameSize = 0.5f;
        /// <summary>How white the palest ground of a place is, by the snow lying there (0..1): fresh snow four fifths, else pale stone or dry sand.</summary>
        public static float GroundWhite(float snow) => Mathf.Lerp(0.35f, 0.8f, Mathf.Clamp01(snow * 2f));

        /// <summary>Whether torch <paramref name="index"/> of those ranked nearest the camera first casts shadows at this step.</summary>
        public static bool Shadowed(FireSpec spec, int rank) => rank < Mathf.Min(spec.ShadowedLights, MaxShadowed);

        /// <summary>
        /// (final) The most torches that cast shadows, whatever the quality gives (a knob: -hacsKnob Fx.FireRules.MaxShadowed=4), and the most torches stood.
        /// One: the torch nearest the camera. A point light's shadow is six views of every man: measured at Pyongyang's night battle (74 men, Mono player,
        /// 1280x720), four shadowed torches p50 16.8 ms and p95 20.6, one 10.9 and 15.6, none 8.7 and 12.9, the day 6.6 and 12.1: about 2 ms a torch.
        /// A place's point lamps cast none beside it (PlaceDressing.ShadowNearest); its spot lamps, one view each, as before.
        /// </summary>
        public static int MaxShadowed = 1, TorchLimit = 99;

        /// <summary>
        /// Whether a torch's shadows would be seen: a man stands within <see cref="ShadowMan"/> m of it (farther out its light is a small part of the moon's and
        /// the sky's, and the shadow it throws is lost in them) and the eye is within <see cref="ShadowEye"/> m. Measured at Agincourt's night (66 men, 1920x1080,
        /// Mono player, dawn-1226): the one shadowed torch 2.3 ms of the frame's 17.2 (p95 18.7 against 15.9 without it, the limit 16.7), with no difference in
        /// the still from the fixed pose, where no man stood by a torch. 0 for either: any way, as it was (-hacsKnob Fx.FireRules.ShadowMan=0,Fx.FireRules.ShadowEye=0).
        /// FIRST VALUES, not yet seen with a man beside a torch.
        /// </summary>
        public static float ShadowMan = 6f, ShadowEye = 35f;
        public static bool ShadowSeen(float toEye, float toMan) => (ShadowMan <= 0f || toMan <= ShadowMan) && (ShadowEye <= 0f || toEye <= ShadowEye);
    }
}
