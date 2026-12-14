using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>What a landed blow throws off the man it struck, besides his blood (FX-B's): a blunt blow knocks dust and fibre out of his clothes, a soaked
    /// man's clothes throw a spray, a snowy one's a puff of snow. Small and short: the blood carries the cut.</summary>
    public struct HitSpec
    {
        public int Dust, Spray, Snow;
        public float Strength, Size;
    }

    /// <summary>The landed blow's rules (lane 5, round 2): only "landed"; its strength the impact's (<see cref="ImpactRules.HitStrength"/>); a cut (an
    /// edge's energy past the light one) throws no dust, a blunt blow does; wet and snow from the place's air.</summary>
    public static class HitRules
    {
        /// <summary>Whether a shot's landing (its text: a body part, "horse", "works" or "missed") kicks up the ground rather than striking someone.</summary>
        public static bool KicksGround(string landed) => landed == "missed" || landed == "works" || string.IsNullOrEmpty(landed);

        public static bool Cut(FightEvent e) => e.Edge >= ImpactRules.EnergyLight && e.Edge >= e.Impulse * 0.5f;

        public static HitSpec Of(FightEvent e, float wet, float snow, float particles)
        {
            var s = new HitSpec();
            if (e.Kind != "landed") return s;
            float strength = ImpactRules.HitStrength(e.Impulse, e.Edge);
            if (strength < 0.05f) return s;
            float share = Mathf.Clamp(particles, 0.3f, 1f);
            s.Strength = strength;
            s.Size = 0.06f + 0.12f * strength;
            if (!Cut(e)) s.Dust = Mathf.RoundToInt((4f + 14f * strength) * share);
            if (wet > 0.3f) s.Spray = Mathf.RoundToInt((6f + 26f * strength) * Mathf.Clamp01(wet) * share);
            if (snow > 0.3f) s.Snow = Mathf.RoundToInt((3f + 10f * strength) * Mathf.Clamp01(snow) * share);
            return s;
        }
    }
}
