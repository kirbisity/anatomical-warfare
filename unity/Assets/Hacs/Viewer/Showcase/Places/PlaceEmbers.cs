using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The breath of a place's coals (12-25, The Last Night): every bed's coals lie in a few surfaces, each a phase, and each phase swells and sinks slowly on its own
    /// (a bed never pulses as one thing: one part brightens as a draught finds it while another greys over). The few lights that stand for a bed's glow on the
    /// walls round it breathe with a phase too, so no wall is lit by coals that are dark. Nothing here makes light of its own: it only moves what a fire already gives.
    /// </summary>
    public sealed class PlaceEmbers : MonoBehaviour
    {
        private struct Coal { public Material Material; public Color Full; public int Phase; }
        private struct Lit { public Light Light; public float Full; public int Phase; }
        private static PlaceEmbers _one;
        private readonly List<Coal> _coals = new List<Coal>();
        private readonly List<Lit> _lights = new List<Lit>();
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        /// <summary>The slowest and fastest a phase breathes (cycles a second) and how low it sinks (share of full).</summary>
        public static float Slow = 0.045f, Fast = 0.21f, Low = 0.38f;

        private static PlaceEmbers One()
        {
            if (_one == null) { var go = new GameObject("Place embers") { hideFlags = HideFlags.HideAndDontSave }; _one = go.AddComponent<PlaceEmbers>(); }
            return _one;
        }

        /// <summary>A coal surface's material: its emission is moved between Low and 1 of <paramref name="full"/>.</summary>
        public static void Add(Material material, Color full, int phase) => One()._coals.Add(new Coal { Material = material, Full = full, Phase = phase });

        /// <summary>A light that stands for a bed's glow: its intensity breathes with <paramref name="phase"/> (a bed's own number: beds do not breathe together).</summary>
        public static void Add(Light light, int phase) => One()._lights.Add(new Lit { Light = light, Full = light.intensity, Phase = phase });

        /// <summary>How bright a phase is now, Low..1: two slow waves and a slower swell, none in step.</summary>
        public static float Level(int phase, float time)
        {
            float a = Mathf.PerlinNoise(time * Fast + phase * 17.3f, phase * 3.1f), b = Mathf.PerlinNoise(time * Slow + phase * 5.7f, 40f + phase);
            return Mathf.Lerp(Low, 1f, Mathf.Clamp01(0.62f * b + 0.5f * a));
        }

        private void Update()
        {
            float t = Time.time;
            for (int i = _coals.Count - 1; i >= 0; i--)
            {
                if (_coals[i].Material == null) { _coals.RemoveAt(i); continue; }
                _coals[i].Material.SetColor(Emission, _coals[i].Full * Level(_coals[i].Phase, t));
            }
            for (int i = _lights.Count - 1; i >= 0; i--)
            {
                if (_lights[i].Light == null) { _lights.RemoveAt(i); continue; }
                _lights[i].Light.intensity = _lights[i].Full * Level(_lights[i].Phase, t);
            }
            if (_coals.Count == 0 && _lights.Count == 0) { _one = null; Destroy(gameObject); }
        }
    }
}
