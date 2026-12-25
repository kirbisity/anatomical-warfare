using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// Lane 5's shared particle pieces: a world-space Particle System driven by <see cref="ParticleSystem.Emit(ParticleSystem.EmitParams, int)"/> and
    /// stepped by <see cref="ParticleSystem.Simulate(float, bool, bool, bool)"/> (the fight's time, so a still is the same each run), and the soft textures.
    /// </summary>
    internal static class FxParts
    {
        /// <summary>A particle material made with a picture of its own, both gone.</summary>
        public static void Lose(Material material)
        {
            if (material == null) return;
            Texture picture = material.GetTexture("_BaseMap");
            Object.DestroyImmediate(material);
            if (picture != null) Object.DestroyImmediate(picture);
        }

        public static ParticleSystem Make(Transform parent, string name, Material material, int most, float gravity, ParticleSystemRenderMode mode = ParticleSystemRenderMode.Billboard)
        {
            var o = new GameObject(name) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(parent, false);
            var s = o.AddComponent<ParticleSystem>();
            s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = s.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.startSpeed = 0f;
            main.gravityModifier = gravity;
            var emission = s.emission;
            emission.enabled = false;
            var shape = s.shape;
            shape.enabled = false;
            var r = o.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = mode;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Prime(s);
            return s;
        }

        /// <summary>A system never played takes no Emit (round 1's probe): start it paused.</summary>
        public static void Prime(ParticleSystem s) => s.Simulate(0.0001f, false, true, false);

        /// <summary>Fade a system's particles out over their life: <paramref name="hold"/> of it at full, then to nothing.</summary>
        public static void FadeOut(ParticleSystem s, float hold)
        {
            var c = s.colorOverLifetime;
            c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, Mathf.Clamp01(hold)), new GradientAlphaKey(0f, 1f) });
            c.color = g;
        }

        /// <summary>A round soft blob (1 in the middle, 0 at the rim).</summary>
        public static Texture2D Soft(int size) => ImpactFx.Bake(size, (u, v) => { float d = Mathf.Sqrt(u * u + v * v); return Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * (3f - 2f * Mathf.Clamp01(1f - d)); });

        /// <summary>A flame's tongue: wide and bright low, narrowing to a soft tip (v up).</summary>
        public static Texture2D Tongue(int size) => ImpactFx.Bake(size, (u, v) =>
        {
            float h = (v + 1f) * 0.5f;                           // 0 at the foot, 1 at the tip
            float half = Mathf.Lerp(0.75f, 0.08f, Mathf.Pow(h, 0.8f));
            float across = Mathf.Clamp01(1f - Mathf.Abs(u) / Mathf.Max(0.01f, half));
            float foot = Mathf.Clamp01(h * 5f);
            return across * across * foot * (1f - h * 0.6f);
        });

        /// <summary>A thin ring (the ripple on water).</summary>
        public static Texture2D Ring(int size) => ImpactFx.Bake(size, (u, v) => { float d = Mathf.Sqrt(u * u + v * v); float x = (d - 0.86f) / 0.07f; return Mathf.Exp(-x * x) * (d < 1f ? 1f : 0f); });
    }
}
