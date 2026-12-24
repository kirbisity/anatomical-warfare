using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>One shake of the pad: the heavy motor and the light one (0 to 1), and how long (s).</summary>
    public readonly struct PadPulse
    {
        public PadPulse(float low, float high, float seconds) { Low = low; High = high; Seconds = seconds; }
        public float Low { get; }
        public float High { get; }
        public float Seconds { get; }
        public bool None => Seconds <= 0f;
    }

    /// <summary>
    /// What the hands feel of the player's own fight: a blow given is a light, short knock, one turned by a guard lighter still, one taken heavy, by how hard it was; a deflection sharp.
    /// Shakes that meet are not added: the strongest is felt.
    /// </summary>
    public sealed class PadRumble
    {
        private readonly List<(PadPulse Pulse, double At)> _on = new List<(PadPulse, double)>();

        /// <param name="kind">The feel event's kind: "landed", "shot", "glance", "blocked", "bladeBlock", "parry". Any other is not felt.</param>
        /// <param name="gave">The player gave the blow; else he took it.</param>
        /// <param name="hit">How hard it was, 0 to 1.</param>
        public static PadPulse Of(string kind, bool gave, float hit)
        {
            hit = Math.Max(0f, Math.Min(1f, hit));
            switch (kind)
            {
                case "landed":
                case "shot": return gave ? new PadPulse(0.12f + 0.25f * hit, 0.3f + 0.25f * hit, 0.09f) : new PadPulse(0.45f + 0.5f * hit, 0.35f + 0.3f * hit, 0.2f + 0.15f * hit);
                case "glance": return gave ? new PadPulse(0.05f, 0.28f, 0.06f) : new PadPulse(0.25f, 0.3f, 0.11f);
                case "blocked":
                case "bladeBlock": return gave ? new PadPulse(0.08f, 0.35f, 0.07f) : new PadPulse(0.28f + 0.15f * hit, 0.4f, 0.12f);
                // (his own blade turned aside; or he turned the other's: sharp and short)
                case "parry": return gave ? new PadPulse(0.3f, 0.45f, 0.14f) : new PadPulse(0.1f, 0.75f, 0.09f);
                default: return default;
            }
        }

        public void Add(PadPulse pulse, double now) { if (!pulse.None) _on.Add((pulse, now)); }

        public void Clear() => _on.Clear();

        /// <summary>The two motors now, each fading over its last third; 0 and 0 with nothing on.</summary>
        public (float Low, float High) Levels(double now, float strength = 1f)
        {
            float low = 0, high = 0;
            for (int i = _on.Count - 1; i >= 0; i--)
            {
                (PadPulse p, double at) = _on[i];
                float left = 1f - (float)((now - at) / p.Seconds);
                if (left <= 0f) { _on.RemoveAt(i); continue; }
                float share = Math.Min(1f, left * 3f);
                low = Math.Max(low, p.Low * share);
                high = Math.Max(high, p.High * share);
            }
            return (Math.Min(1f, low * strength), Math.Min(1f, high * strength));
        }
    }
}
