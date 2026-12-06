using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// Sparks where steel meets steel (slice F1; Unity's ParticleSystem with URP's particle shader, added, bright enough for the bloom): a burst of hot streaks and a flash at
    /// the point of each of the record's steel events (a clash, a blade block, a parry, a block, a deflection, a glance) as the playhead passes its frame. Where the record gives
    /// no point the place is where the two men's blades come closest at that frame. Stepped by the fight's own time, so a slowed shot slows them too, and a still after a run of
    /// frames shows what the run struck.
    /// </summary>
    public sealed class ShowcaseSparks
    {
        private readonly GameObject _object;
        private readonly ParticleSystem _streaks, _flash;
        private readonly Material _material;
        private readonly Texture2D _dot;
        private readonly List<ShowcaseCut.Moment> _due = new List<ShowcaseCut.Moment>();
        private float _last = -1;
        private System.Random _random = new System.Random(7);
        /// <summary>Slice FX-A: set while <see cref="Fx.ImpactFx"/> draws the sparks (from the record's impulses and the page's rules): these first sparks stand down.</summary>
        public static bool Superseded;
        public bool On = true;
        public int Struck;

        public ShowcaseSparks(Transform parent)
        {
            _object = new GameObject("Showcase sparks") { hideFlags = HideFlags.DontSave };
            _object.transform.SetParent(parent, false);
            _dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 16f;
                    float a = Mathf.Clamp01(1f - d);
                    _dot.SetPixel(x, y, new Color(1, 1, 1, a * a * a));
                }
            _dot.Apply();
            _material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { hideFlags = HideFlags.DontSave };
            _material.SetFloat("_Surface", 1);
            _material.SetFloat("_Blend", 2);   // additive
            _material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            _material.SetFloat("_ZWrite", 0);
            _material.SetOverrideTag("RenderType", "Transparent");
            _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _material.EnableKeyword("_BLENDMODE_ADD");
            _material.renderQueue = 3100;
            _material.SetTexture("_BaseMap", _dot);
            _material.SetColor("_BaseColor", new Color(2.6f, 2.2f, 1.7f, 1f));   // (above 1: the bloom takes them)

            _streaks = Make("Sparks", ParticleSystemRenderMode.Stretch, 600);
            var main = _streaks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.55f);
            main.gravityModifier = 1.1f;
            var size = _streaks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.2f)));
            var colour = _streaks.colorOverLifetime;
            colour.enabled = true;
            var cool = new Gradient();
            cool.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.8f), 0), new GradientColorKey(new Color(1f, 0.55f, 0.15f), 0.45f), new GradientColorKey(new Color(0.8f, 0.2f, 0.05f), 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1) });
            colour.color = cool;
            var r = _streaks.GetComponent<ParticleSystemRenderer>();
            r.velocityScale = 0.02f;
            r.lengthScale = 1.2f;

            _flash = Make("Spark flash", ParticleSystemRenderMode.Billboard, 32);
            var fm = _flash.main;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.07f, 0.1f);
            var fs = _flash.sizeOverLifetime;
            fs.enabled = true;
            fs.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.4f)));
            var fc = _flash.colorOverLifetime;
            fc.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            fc.color = fade;
        }

        private ParticleSystem Make(string name, ParticleSystemRenderMode mode, int most)
        {
            var o = new GameObject(name) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_object.transform, false);
            var system = o.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.maxParticles = most;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var renderer = o.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _material;
            renderer.renderMode = mode;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        /// <summary>The steel events to strike (the cut's list of the record's moments; any others are ignored).</summary>
        public void Load(IEnumerable<ShowcaseCut.Moment> moments)
        {
            _due.Clear();
            foreach (ShowcaseCut.Moment m in moments) if (m.Steel) _due.Add(m);
            Clear();
        }

        public void Clear()
        {
            _streaks.Clear(true);
            _flash.Clear(true);
            _last = -1;
            _random = new System.Random(7);
        }

        public void Destroy()
        {
            if (_object != null) Object.DestroyImmediate(_object);
            if (_material != null) Object.DestroyImmediate(_material);
            if (_dot != null) Object.DestroyImmediate(_dot);
        }

        /// <summary>The playhead is at <paramref name="seconds"/> of the fight (the drawn frame <paramref name="frame"/>): strike what it passed since the last call, and step the sparks by the time.</summary>
        public void Update(float seconds, FrameBuffer frame)
        {
            _object.SetActive(On && !Superseded);
            if (!On || Superseded) return;
            float dt = _last < 0 ? 0 : seconds - _last;
            if (dt < 0 || dt > 0.5f) { Clear(); dt = 0; _last = seconds; return; }
            foreach (ShowcaseCut.Moment m in _due)
                if (m.Seconds > _last && m.Seconds <= seconds) Strike(m, frame, seconds - m.Seconds);
            _last = seconds;
            if (dt > 0)
            {
                _streaks.Simulate(dt, true, false, false);
                _flash.Simulate(dt, true, false, false);
            }
        }

        private void Strike(ShowcaseCut.Moment m, FrameBuffer frame, float late)
        {
            Vector3 at = m.Point;
            if (at.sqrMagnitude < 1e-6f && frame != null && m.A >= 0 && m.B >= 0 && m.A < frame.FighterCount && m.B < frame.FighterCount) at = BladesMeet(frame, m.A, m.B);
            if (at.sqrMagnitude < 1e-6f) return;
            // a small burst: steel on steel throws few sparks, and they die within a few frames and a hand's breadth or two (a close shot is a metre from them)
            int count = m.Kind == "clash" || m.Kind == "bladeBlock" ? 22 : 14;
            var p = new ParticleSystem.EmitParams();
            for (int k = 0; k < count; k++)
            {
                Vector3 way = new Vector3(Next() * 2 - 1, Next() * 1.6f - 0.3f, Next() * 2 - 1).normalized;
                p.position = at;
                p.velocity = way * (1.2f + 2.6f * Next());
                p.startSize = 0.008f + 0.008f * Next();
                p.startLifetime = 0.1f + 0.22f * Next();
                p.startColor = new Color(1f, 0.9f, 0.7f, 1f);
                _streaks.Emit(p, 1);
            }
            var f = new ParticleSystem.EmitParams { position = at, startSize = 0.18f, startLifetime = 0.07f, startColor = new Color(1f, 0.92f, 0.75f, 1f), velocity = Vector3.zero };
            _flash.Emit(f, 1);
            Struck++;
            if (late > 0)
            {
                _streaks.Simulate(late, true, false, false);
                _flash.Simulate(late, true, false, false);
            }
        }

        private float Next() => (float)_random.NextDouble();

        /// <summary>Where the two men's main blades come nearest (the middle of the two nearest points of the segments tail to tip).</summary>
        public static Vector3 BladesMeet(FrameBuffer f, int a, int b)
        {
            Vector3 p1 = V(f.Main, a * 6), q1 = V(f.Main, a * 6 + 3), p2 = V(f.Main, b * 6), q2 = V(f.Main, b * 6 + 3);
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float aa = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), ff = Vector3.Dot(d2, r);
            float s, t;
            if (aa < 1e-8f || e < 1e-8f) return (q1 + q2) * 0.5f;
            float c = Vector3.Dot(d1, r), bb = Vector3.Dot(d1, d2), den = aa * e - bb * bb;
            s = den > 1e-8f ? Mathf.Clamp01((bb * ff - c * e) / den) : 0f;
            t = (bb * s + ff) / e;
            if (t < 0) { t = 0; s = Mathf.Clamp01(-c / aa); }
            else if (t > 1) { t = 1; s = Mathf.Clamp01((bb - c) / aa); }
            return (p1 + d1 * s + p2 + d2 * t) * 0.5f;
        }

        private static Vector3 V(float[] a, int i) => new Vector3(a[i], a[i + 1], a[i + 2]);
    }
}
