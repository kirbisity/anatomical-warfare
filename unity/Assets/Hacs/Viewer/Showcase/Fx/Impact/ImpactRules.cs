using System;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// The page's own rules for what a meeting of weapons and a body on the ground throw (slice FX-A): every number is the JS source's, with the file and the name it is read from.
    /// Nothing here draws; <see cref="ImpactPlan"/> applies them to the record and <see cref="ImpactFx"/> draws what they say. Free (Unity's own) is only how it looks.
    /// </summary>
    public static class ImpactRules
    {
        /// <summary>One kind of spark burst: src/hitfeel.js HITFEEL.sparks.clash and .deflect. Pairs are [at the lightest, at the heaviest].</summary>
        public sealed class SparkSpec
        {
            public float[] Count, SpeedMost, Life, Width, FlashSize, LightPeak;
            public float Speed, Cone, Loose, Tint, Gravity, FlashSeconds, LightSeconds, LightRange;
            public Color Flash, LightColour;
        }

        // src/hitfeel.js:124 HITFEEL.sparks.clash
        public static readonly SparkSpec Clash = new SparkSpec
        {
            Count = new[] { 4f, 24f }, Speed = 1.5f, SpeedMost = new[] { 3.5f, 7.5f }, Life = new[] { 0.12f, 0.5f }, Width = new[] { 0.004f, 0.007f },
            Cone = 0.9f, Loose = 0.5f, Tint = 0.3f, Gravity = 1f,
            FlashSize = new[] { 0.05f, 0.15f }, Flash = new Color(1.4f, 1.1f, 0.7f), FlashSeconds = 0.05f,
            LightPeak = new[] { 0f, 1.2f }, LightColour = new Color(1f, 0.7f, 0.4f), LightSeconds = 0.03f, LightRange = 5f,
        };

        // src/hitfeel.js:126 HITFEEL.sparks.deflect
        public static readonly SparkSpec Deflect = new SparkSpec
        {
            Count = new[] { 55f, 120f }, Speed = 4f, SpeedMost = new[] { 10f, 16f }, Life = new[] { 0.15f, 0.6f }, Width = new[] { 0.009f, 0.017f },
            Cone = 3f, Loose = 0.25f, Tint = 0.6f, Gravity = 0.6f,
            FlashSize = new[] { 0.3f, 0.5f }, Flash = new Color(3.2f, 2f, 0.8f), FlashSeconds = 0.09f,
            LightPeak = new[] { 4f, 7f }, LightColour = new Color(1f, 0.72f, 0.38f), LightSeconds = 0.06f, LightRange = 6f,
        };

        /// <summary>src/hitfeel.js HITFEEL.sparks.impulse: a meeting's impulse (N s) on a log scale between these is its strength (0..1).</summary>
        public const float SparkImpulseLight = 0.5f, SparkImpulseHeavy = 12f;
        /// <summary>HITFEEL.sparks.big: a big deflect is a deflect and this much more of it. .glance.strength: an edge turned off plate. .crowd: a crowd meeting's share.</summary>
        public const float BigDeflect = 1.4f, GlanceStrength = 0.3f, CrowdShare = 0.35f;
        /// <summary>HITFEEL.sparks.tier.high.</summary>
        public const float TierHigh = 1f;

        public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        public static float Mix(float[] pair, float share) => pair[0] + (pair[1] - pair[0]) * share;

        /// <summary>
        /// The most a spark's light may burn (its intensity): the ground straight under it, <paramref name="height"/> m below, gets no more than a share of the light the day
        /// gives that ground (<paramref name="day"/>, in the same measure). Both are thrown back by the same surface, so a bright ground (snow) and a dark one (mud) are lit up alike and neither
        /// is blown out; the men beside the spark, a hand from it, are still lit many times over.
        /// </summary>
        public static float LightMost(float day, float height, float luma) => LightShare * Mathf.Max(day, LeastDay) * Mathf.Max(height, LeastHeight) * Mathf.Max(height, LeastHeight) / Mathf.Max(luma, 0.05f);
        public const float LightShare = 0.5f, LeastDay = 0.15f, LeastHeight = 0.6f;

        /// <summary>src/combatfx.js sparkStrength: a meeting's strength for its sparks (0..1), its impulse on a log scale.</summary>
        public static float SparkStrength(float impulse) =>
            impulse > SparkImpulseLight ? Clamp01(Mathf.Log(impulse / SparkImpulseLight) / Mathf.Log(SparkImpulseHeavy / SparkImpulseLight)) : 0f;

        /// <summary>
        /// src/combatfx.js sparkWay: the way a meeting's sparks are thrown: the slide less its part along the contact's normal, as a unit vector into <paramref name="way"/>; returns the
        /// share of the motion that was across (0: they met square, and nothing says which way; <paramref name="way"/> is then zero).
        /// </summary>
        public static float SparkWay(Vector3 slide, Vector3 normal, bool given, out Vector3 way)
        {
            way = Vector3.zero;
            if (!given) return 0f;
            float speed = slide.magnitude;
            if (!(speed > 1e-6f)) return 0f;
            Vector3 across = slide - normal * Vector3.Dot(slide, normal);
            float length = across.magnitude;
            if (!(length > 1e-6f)) return 0f;
            way = across / length;
            return length / speed;
        }

        // ---- the hit feel (src/hitfeel.js)

        /// <summary>HITFEEL.impulse and .energy: the blow's strength on a log scale of its impulse (N s) or its edge's energy (J).</summary>
        public const float ImpulseLight = 4f, ImpulseHeavy = 70f, EnergyLight = 10f, EnergyHeavy = 150f;

        private static float LogShare(float value, float light, float heavy) => value > light ? Clamp01(Mathf.Log(value / light) / Mathf.Log(heavy / light)) : 0f;

        /// <summary>src/hitfeel.js hitStrength: a blow's strength, 0..1, from its impulse or its edge's energy, whichever is more.</summary>
        public static float HitStrength(float impulse, float edge) => Mathf.Max(LogShare(impulse, ImpulseLight, ImpulseHeavy), LogShare(edge, EnergyLight, EnergyHeavy));

        /// <summary>The beats hitfeel.js tells apart, each with its floor (the least strength it is felt at) and its share of the camera's jolt (kick) and narrowing (fov): HITFEEL.beats.</summary>
        public enum Beat { Hit, Block, Deflect, BigDeflect }

        public static float Floor(Beat b) => b == Beat.Deflect ? 0.55f : b == Beat.BigDeflect ? 1f : 0f;
        public static float KickShare(Beat b) => b == Beat.Block ? 0.8f : b == Beat.Deflect ? 1.3f : b == Beat.BigDeflect ? 1.8f : 1f;
        public static float FovShare(Beat b) => b == Beat.Block ? 0.5f : b == Beat.Deflect ? 1.2f : b == Beat.BigDeflect ? 1.5f : 1f;

        /// <summary>HITFEEL.share: landed in full; his own stopped on a guard (blocked) a little; a blow he deflects in full.</summary>
        public const float ShareLanded = 1f, ShareBlocked = 0.3f, ShareGuarded = 0.45f, ShareDeflected = 1f;
        /// <summary>HITFEEL.kick: metres at full strength, Hz, decay (s), kept (s). HITFEEL.fov: degrees at full strength, and the time (s) it eases back.</summary>
        public const float KickMetres = 0.03f, KickHz = 9f, KickDecay = 0.06f, KickSeconds = 0.3f, FovDegrees = 2.2f, FovSeconds = 0.28f;

        // ---- the blade's trail (src/hitfeel.js:154 HITFEEL.trail)

        public const float TrailSeconds = 0.13f, TrailFrom = 6f, TrailFull = 14f, TrailInner = 0.45f, TrailPeak = 0.32f;
        public const int TrailSteps = 3, TrailSamples = 40;
        public static readonly Color TrailColour = new Color(0.92f, 0.95f, 1f);

        // ---- the ground's dust (src/grounddust.js GROUND_DUST)

        /// <summary>A mark in ground that keeps one (free: the page has none): a foot's length, and a body part's width at weight 1 (m).</summary>
        public const float PrintFoot = 0.3f, PrintBody = 0.2f, PrintTouch = 0.18f;
        public const float TouchHeight = 0.09f, RestSpeed = 0.35f, Soft = 1.8f, Hard = 7.5f, Scrape = 0.03f, Slide = 1.1f, TrailPerSecond = 5f;
        public const float DustCount = 6f, DustThrow = 1.7f, DustUp = 0.55f, DustRise = -0.04f;
        /// <summary>GROUND_DUST.bodies: the men read each frame.</summary>
        public const int DustMen = 14;
        /// <summary>The most men whose feet leave prints, where the ground keeps them (free: the page has none); and how far (m) a print's middle is before the ankle over it.</summary>
        public const int PrintMen = 48;
        public const float PrintAhead = 0.03f;
        public static readonly float[] DustSize = { 0.45f, 1.3f }, DustLife = { 1.4f, 4.2f }, DustThick = { 0.2f, 0.55f };

        /// <summary>The dust that settles (<see cref="ImpactPlan.Ground.Settles"/>): a puff's size (m) and life (s) at the lightest and the heaviest, its rise over the page's, and how thick the lightest is
        /// (the whole of it from a strength of <see cref="SettleWhole"/>). A fall's cloud stands a second or so, under the knee.</summary>
        public static readonly float[] SettleSize = { 0.3f, 1.35f }, SettleLife = { 0.7f, 1.7f };
        public const float SettleRise = 0.5f, SettleThin = 0.2f, SettleWhole = 0.5f;
        public static float SettleThick(float strength) => SettleThin + (1f - SettleThin) * Clamp01(strength / SettleWhole);

        /// <summary>The parts GROUND_DUST.parts reads, each with its weight in the rule (a foot 1; the hips carry the trunk; a hand next to nothing), and the skin radius slot of FighterInfo.Radii it rides on.</summary>
        public static readonly int[] DustParts = { Sim.P.LFoot, Sim.P.RFoot, Sim.P.LKnee, Sim.P.RKnee, Sim.P.Pelvis, Sim.P.LShoulder, Sim.P.RShoulder, Sim.P.Head, Sim.P.LHand, Sim.P.RHand, Sim.P.LElbow, Sim.P.RElbow };
        public static readonly float[] DustWeights = { 1f, 1f, 1.1f, 1.1f, 2.6f, 1.5f, 1.5f, 1f, 0.5f, 0.5f, 0.7f, 0.7f };
        // (FighterInfo.Radii: head 0, trunk 1, upper arm 2, forearm 3, thigh 4, shank 5, hand 6, foot 7, neck 8)
        public static readonly int[] DustRadiusSlot = { 7, 7, 5, 5, 1, 2, 2, 0, 6, 6, 3, 3 };

        /// <summary>src/audio/surface.js PLACE_SURFACE and GROUND_DUST.loose: how much dust each ground gives when dry (sand all of it, bare trodden earth under half, the rest none).</summary>
        public static float LooseOf(string place)
        {
            switch (place)
            {
                case "sengoku": case "plain": case "hospitallerFort": case "cajamarca": case "mobei": case "carrhae": case "cerignola": case "pearlRiver": return 0.45f;
                case "colosseum": case "coastFort": case "coastVillage": return 1f;
                default: return 0f;
            }
        }

        /// <summary>grounddust.js updateGroundDust: wet ground gives less, by (1 - wet)^2; none under snow.</summary>
        public static float DryShare(float wet, bool snow) => snow ? 0f : Mathf.Pow(1f - Mathf.Min(1f, wet), 2f);
    }
}
