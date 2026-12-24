using UnityEngine;
using UnityEngine.Rendering;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// (12-24) Breath in the cold: where the weather is cold (<see cref="WeatherPlan.Cold"/>: snow falling or lying, a winter place) every man on his feet or down but
    /// alive near the camera breathes out a small cloud from his mouth, each on his own beat, that rolls forward, rises a little, widens and is gone in a second or two,
    /// leaning with the place's wind. One particle system, puffs emitted by the fight's time (a slowed playhead breathes slowly; a seek starts clean). Only the men within
    /// <see cref="Reach"/> of the camera, the nearest <see cref="MostMen"/>: a battle of five hundred costs what its front rank does.
    /// </summary>
    public sealed class BreathFx
    {
        /// <summary>The look, live: how far from the camera men's breath is drawn (m), how many men at most, a breath's seconds, the share of it breathed out, puffs a second
        /// while breathing out, a puff's first size and its growth, its thickness, its speed out of the mouth (m/s), the share of the wind it takes, and which way the
        /// shoulders' cross faces.</summary>
        public static float Reach = 26f, Beat = 2.7f, Out = 0.42f, Puffs = 26f, Size = 0.028f, Grow = 6f, Thick = 0.13f, Speed = 0.85f, WindShare = 0.22f, FaceSign = 1f;
        /// <summary>The mouth in the head's own frame (m): forward of the head's middle, below it, and how far before the lips a puff is born.</summary>
        public static float MouthForward = 0.1f, MouthDown = 0.062f, MouthClear = 0.035f;
        public static int MostMen = 32;

        private readonly GameObject _object;
        private readonly ParticleSystem _mist;
        private readonly Material _material;
        private readonly Texture2D _puff;
        private float _last = float.NaN;
        private readonly System.Collections.Generic.List<(float d, int i)> _near = new System.Collections.Generic.List<(float d, int i)>();

        /// <summary>Puffs in the air now, and men breathing (the proof reads them).</summary>
        public int Now => _mist != null ? _mist.particleCount : 0;
        public int Men { get; private set; }
        /// <summary>The last frame's men breathing and puffs in the air, for the live tuner's `get`.</summary>
        public static int SeenMen, SeenPuffs;

        public BreathFx(Transform parent)
        {
            _object = new GameObject("Breath") { hideFlags = HideFlags.DontSave };
            _object.transform.SetParent(parent, false);
            _puff = ImpactFx.Bake(48, (x, y) => Mathf.Exp(-(x * x + y * y) * 3.4f) * Mathf.Clamp01(1.5f - 1.5f * Mathf.Sqrt(x * x + y * y)));
            _material = ImpactFx.ParticleMaterial(_puff, false, Color.white, false);
            // (soft where it meets a face, a hat's brim, a blade: URP's particles fade by the scene's depth over the last 15 cm; it needs the camera's depth texture, and without one draws as before)
            _material.EnableKeyword("_SOFTPARTICLES_ON");
            _material.SetFloat("_SoftParticlesEnabled", 1f);
            _material.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / 0.15f, 0f, 0f));
            _mist = _object.AddComponent<ParticleSystem>();
            _mist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _mist.useAutoRandomSeed = false;
            _mist.randomSeed = 4177u;
            var main = _mist.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            main.startSpeed = 0f;
            main.gravityModifier = -0.012f;
            var emission = _mist.emission;
            emission.enabled = false;
            var shape = _mist.shape;
            shape.enabled = false;
            var size = _mist.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f, 0f, 6f), new Keyframe(1f, Grow, 1.2f, 0f)));
            var fade = _mist.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.22f), new GradientAlphaKey(0.4f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(g);
            var drag = _mist.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 100f;
            drag.dampen = 0f;
            drag.drag = 1.6f;
            drag.multiplyDragByParticleSize = false;
            drag.multiplyDragByParticleVelocity = false;
            var drift = _mist.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            var renderer = _object.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 0.2f;
        }

        private static float Hash(int man, int salt)
        {
            uint h = (uint)(man * 374761393 + salt * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / 16777216f;
        }

        /// <summary>
        /// The playhead is at <paramref name="seconds"/> and the drawn frame <paramref name="drawn"/>: breathe for the men near <paramref name="camera"/> while
        /// <paramref name="cold"/>, in <paramref name="wind"/> (m/s, Unity axes), the mist under the dust's light (<paramref name="light"/>: dark at night).
        /// </summary>
        public void Update(IFrameSource source, FrameBuffer drawn, float seconds, Camera camera, bool cold, Vector3 wind, ShowcaseDust light, BodyRenderer bodies = null)
        {
            _object.SetActive(cold);
            if (!cold || source == null || drawn == null || camera == null) { _last = float.NaN; return; }
            float dt = float.IsNaN(_last) ? float.PositiveInfinity : seconds - _last;
            var drift = _mist.velocityOverLifetime;
            drift.x = wind.x * WindShare; drift.y = 0f; drift.z = wind.z * WindShare;
            Color tone = light != null ? light.Shade(new Color(0.93f, 0.95f, 1f, Thick)) : new Color(0.9f, 0.92f, 0.96f, Thick);
            Near(source, drawn, camera);
            if (dt < 0f || dt > 0.5f)
            {
                // (a seek, a wind back, a new shot: the breath of the last two seconds breathed again from where the men stand now, by the same beats, so the
                // moment looks as it did when it was played to)
                _mist.Clear(true);
                _mist.Simulate(0.0001f, false, true, false);
                const float back = 2f, step = 0.1f;
                for (float t = seconds - back; t < seconds - 1e-4f; t += step)
                {
                    float to = Mathf.Min(seconds, t + step);
                    Breathe(drawn, t, to, tone, bodies);
                    _mist.Simulate(to - t, false, false, false);
                }
            }
            else if (dt > 0f)
            {
                Breathe(drawn, seconds - dt, seconds, tone, bodies);
                _mist.Simulate(dt, false, false, false);
            }
            _last = seconds;
            SeenMen = Men; SeenPuffs = _mist.particleCount;
        }

        /// <summary>The men whose breath is drawn: alive, within <see cref="Reach"/> of the camera, the nearest <see cref="MostMen"/>.</summary>
        private void Near(IFrameSource source, FrameBuffer drawn, Camera camera)
        {
            Vector3 eye = camera.transform.position;
            int count = Mathf.Min(source.FighterCount, drawn.FighterCount);
            _near.Clear();
            float reach = Reach * Reach;
            for (int i = 0; i < count; i++)
            {
                if (FrameFlags.State(drawn.Flags[i]) == FrameFlags.Out) continue;
                float d = (drawn.Particle(i, P.Head) - eye).sqrMagnitude;
                if (d < reach) _near.Add((d, i));
            }
            if (_near.Count > MostMen) { _near.Sort((x, y) => x.d.CompareTo(y.d)); _near.RemoveRange(MostMen, _near.Count - MostMen); }
            Men = _near.Count;
        }

        /// <summary>The puffs owed between two fight times (the puffs are numbered by the fight's clock, so the same time gives the same puffs however it is reached).</summary>
        private void Breathe(FrameBuffer drawn, float fromSeconds, float toSeconds, Color tone, BodyRenderer bodies)
        {
            var p = new ParticleSystem.EmitParams();
            float step = 1f / Puffs;
            int from = Mathf.FloorToInt(fromSeconds / step), to = Mathf.FloorToInt(toSeconds / step);
            if (to <= from) return;
            foreach ((float _, int man) in _near)
            {
                // (his own beat: 0.8 to 1.25 of the common one, from where his number puts him in it)
                float beat = Beat * (0.8f + 0.45f * Hash(man, 1)), start = Hash(man, 2);
                Vector3 head = drawn.Particle(man, P.Head), neck = drawn.Particle(man, P.Neck);
                Vector3 across = drawn.Particle(man, P.RShoulder) - drawn.Particle(man, P.LShoulder);
                Vector3 facing = Vector3.Cross(across, Vector3.up);
                if (facing.sqrMagnitude < 1e-6f) continue;
                facing = facing.normalized * FaceSign;
                Vector3 up = (head - neck).sqrMagnitude > 1e-6f ? (head - neck).normalized : Vector3.up;
                // (12-24: by the head's own frame where he has one (its x where he looks, its bone up to the crown): by the shoulders the breath of a turned head lay on
                // his cheek. Born a little before the lips, never on the skin)
                if (bodies != null && bodies.HeadFrame(man, out BoneFrame f))
                {
                    var looks = new Vector3((float)f.X.X, (float)f.X.Y, (float)f.X.Z);
                    var crown = new Vector3((float)(f.End.X - f.Origin.X), (float)(f.End.Y - f.Origin.Y), (float)(f.End.Z - f.Origin.Z));   // (the bone runs from the head's middle up its crown)
                    if (looks.sqrMagnitude > 1e-6f && crown.sqrMagnitude > 1e-6f)
                    {
                        facing = looks.normalized; up = crown.normalized;
                        head = new Vector3((float)f.Origin.X, (float)f.Origin.Y, (float)f.Origin.Z);
                    }
                }
                Vector3 mouth = head + facing * (MouthForward + MouthClear) - up * MouthDown;
                for (int k = from + 1; k <= to && k <= from + 8; k++)
                {
                    float phase = Mathf.Repeat(k * step / beat + start, 1f);
                    if (phase > Out) continue;
                    // (strongest as the breath starts, dying to its end)
                    float push = 1f - 0.7f * phase / Out;
                    float r1 = Hash(man * 31 + k, 3), r2 = Hash(man * 31 + k, 4), r3 = Hash(man * 31 + k, 5);
                    p.position = mouth;
                    p.velocity = (facing + Vector3.up * 0.22f + new Vector3(r1 - 0.5f, (r2 - 0.5f) * 0.6f, r3 - 0.5f) * 0.3f) * (Speed * push);
                    p.startLifetime = 0.7f + 0.4f * r2;
                    p.startSize = Size * (0.8f + 0.5f * r3);
                    p.startColor = tone;
                    p.rotation = r1 * 360f;
                    _mist.Emit(p, 1);
                }
            }
        }

        public void Destroy()
        {
            if (_object != null) Object.DestroyImmediate(_object);
            foreach (Object o in new Object[] { _material, _puff }) if (o != null) Object.DestroyImmediate(o);
        }
    }
}
