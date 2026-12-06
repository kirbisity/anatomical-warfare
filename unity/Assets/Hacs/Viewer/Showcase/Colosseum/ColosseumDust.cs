using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase.Colosseum
{
    /// <summary>The sand's dust's values (the live loop's colosseum.Dust.*).</summary>
    [System.Serializable]
    public sealed class DustLook
    {
        public bool On = true;
        /// <summary>The puffs' light in the sun and under the awning (their colour; alpha: how thick).</summary>
        public Color Lit = new Color(1.0f, 0.93f, 0.78f, 0.34f), Shade = new Color(0.50f, 0.43f, 0.33f, 0.30f);
        /// <summary>A foot moving this fast on the sand (m/s) starts to raise dust; how many puffs a metre it scuffs; a puff's size (m, young and old) and life (s).</summary>
        public float Scuff = 0.7f, PerMetre = 5f, Young = 0.22f, Old = 1.1f, Life = 2.6f;
        /// <summary>The spray off a planted foot and off a blow that lands (puffs thrown low and fast), a fall's cloud, and how far up the dust rises (m/s).</summary>
        public float Plant = 5f, Blow = 9f, Fall = 26f, Rise = 0.22f, Throw = 1.5f;
        /// <summary>The dust that hangs round the fight: how many slow wisps, their size and how thick, within so many metres of the men.</summary>
        public int Hanging = 46;
        public float HangSize = 2.6f, HangThick = 0.5f, HangRound = 6.5f, HangTall = 1.5f;
        public int Seed = 5;
        /// <summary>The dust thins toward the camera (gone at a hand's breadth, whole from this far, m) and above the men's knees (the share left at head height).</summary>
        public float Near = 3.5f, HighThin = 0.4f;
    }

    /// <summary>
    /// The dust of the Colosseum's dry sand (slice C1): puffs scuffed up by every foot that moves on the ground, a low spray where a foot is planted or a blow lands, a
    /// rolling cloud where a man goes down, and slow wisps that hang round the fight. All of it is planned once from the record (the men's feet, the record's events,
    /// the frames' flags) and drawn for the fight's second asked, with no state between frames: a still at any second is the same however it was reached. Each puff takes
    /// the sun where the awning lets it through (<see cref="ColosseumGobo.Through"/>), so the dust lights up in the shafts and goes brown in the shade.
    /// Decorative (D30): nothing here is the sim's.
    /// </summary>
    public sealed class ColosseumDust
    {
        private struct Puff { public float Born, Life, Young, Old, Thick, Turn; public Vector3 At, Way; }
        private readonly List<Puff> _puffs = new List<Puff>();
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly Texture2D _texture;
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color> _colours = new List<Color>();
        private readonly List<int> _indices = new List<int>();
        private readonly List<(float far, int puff)> _order = new List<(float, int)>();
        private float _longest = 1f;
        public int Planned => _puffs.Count;
        public int Drawn { get; private set; }

        public ColosseumDust(IFrameSource source, DustLook d)
        {
            _mesh = new Mesh { name = "Colosseum dust", hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            _texture = new Texture2D(64, 64, TextureFormat.RGBA32, true) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var rng = new System.Random(d.Seed);
            float R() => (float)rng.NextDouble();
            // (a soft lump, not a disc: three blobs off the middle)
            Vector2[] blobs = { new Vector2(0f, 0f), new Vector2(0.28f, 0.18f), new Vector2(-0.24f, 0.2f), new Vector2(0.05f, -0.3f) };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float u = (x + 0.5f) / 64f * 2f - 1f, v = (y + 0.5f) / 64f * 2f - 1f, a = 0f;
                    for (int b = 0; b < blobs.Length; b++) { float r = (new Vector2(u, v) - blobs[b]).magnitude / (b == 0 ? 0.78f : 0.55f); a = Mathf.Max(a, Mathf.Clamp01(1f - r * r)); }
                    a *= Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))) * 6f);
                    _texture.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            _texture.Apply(true);
            _material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { hideFlags = HideFlags.DontSave };
            _material.SetFloat("_Surface", 1); _material.SetFloat("_Blend", 0);
            _material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); _material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            _material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); _material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            _material.SetFloat("_ZWrite", 0); _material.SetFloat("_Cull", 0);
            _material.SetOverrideTag("RenderType", "Transparent");
            _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _material.renderQueue = 3000;
            _material.SetTexture("_BaseMap", _texture);
            _material.SetColor("_BaseColor", Color.white);
            if (source == null || source.FrameCount < 2 || !d.On) return;

            void Add(float born, Vector3 at, Vector3 way, float strength, float size = 1f, float life = 1f)
            {
                var p = new Puff
                {
                    Born = born, Life = d.Life * life * (0.7f + 0.6f * R()), Young = d.Young * size * (0.7f + 0.6f * R()), Old = d.Old * size * (0.7f + 0.6f * R()),
                    Thick = Mathf.Clamp01(strength), Turn = R() * 6.2832f, At = at, Way = way,
                };
                _longest = Mathf.Max(_longest, p.Life);
                _puffs.Add(p);
            }
            Vector3 Round(float reach) { float a = R() * 6.2832f, r = reach * Mathf.Sqrt(R()); return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); }

            FrameBuffer now = source.CreateBuffer(), before = source.CreateBuffer();
            int step = Mathf.Max(1, Mathf.RoundToInt(1f / 30f / source.FrameSeconds));
            float dt = step * source.FrameSeconds;
            int men = source.FighterCount;
            var down = new bool[men];
            var middle = new List<(float t, Vector3 at)>();
            source.ReadFrame(0, before);
            for (int f = step; f < source.FrameCount; f += step)
            {
                source.ReadFrame(f, now);
                float t = f * source.FrameSeconds;
                Vector3 among = Vector3.zero;
                for (int i = 0; i < men; i++)
                {
                    among += now.Particle(i, P.Pelvis);
                    foreach (int foot in new[] { P.LFoot, P.RFoot })
                    {
                        Vector3 a = before.Particle(i, foot), b = now.Particle(i, foot);
                        var slide = new Vector3(b.x - a.x, 0f, b.z - a.z);
                        float speed = slide.magnitude / dt;
                        if (b.y < 0.16f && speed > d.Scuff)
                        {
                            // (a foot dragged or driven across the sand: dust thrown the way it goes, more the faster)
                            float want = slide.magnitude * d.PerMetre * Mathf.Min(2.5f, speed / 2f);
                            int count = (int)want + (R() < want - (int)want ? 1 : 0);
                            for (int k = 0; k < count; k++)
                                Add(t - R() * dt, new Vector3(Mathf.Lerp(a.x, b.x, R()), 0.05f, Mathf.Lerp(a.z, b.z, R())) + Round(0.1f), slide.normalized * speed * 0.22f + Round(0.35f) + Vector3.up * d.Rise * (0.5f + R()), 0.35f + 0.2f * Mathf.Min(3f, speed));
                        }
                        if (a.y > 0.17f && b.y <= 0.17f && a.y - b.y > 0.012f)
                        {
                            // (a foot planted: a ring of sand sprayed low and outward)
                            float hard = Mathf.Clamp01((a.y - b.y) / dt / 1.6f);
                            int count = Mathf.RoundToInt(d.Plant * (0.4f + hard));
                            for (int k = 0; k < count; k++)
                                Add(t, new Vector3(b.x, 0.04f, b.z) + Round(0.08f), Round(1f).normalized * d.Throw * (0.4f + R()) * (0.5f + hard) + Vector3.up * d.Rise * (0.4f + 1.6f * R()), 0.5f + 0.4f * hard, 0.75f, 0.8f);
                        }
                    }
                    bool isDown = FrameFlags.State(now.Flags[i]) != FrameFlags.Up;
                    if (isDown && !down[i])
                    {
                        // (a man down: the sand goes up all round him and rolls out)
                        Vector3 hips = now.Particle(i, P.Pelvis);
                        for (int k = 0; k < Mathf.RoundToInt(d.Fall); k++)
                            Add(t + R() * 0.35f, new Vector3(hips.x, 0.06f, hips.z) + Round(0.7f), Round(1f).normalized * d.Throw * (0.3f + R()) + Vector3.up * d.Rise * (0.5f + 2f * R()), 0.9f, 1.5f, 1.5f);
                    }
                    down[i] = isDown;
                }
                if (men > 0) middle.Add((t, among / men));
                (before, now) = (now, before);
            }
            // a blow that lands or is stopped: the struck man's feet bite and the sand jumps under the pair
            source.ReadFrame(0, now);
            foreach (FightEvent e in source.Events)
            {
                if (!e.Has(FightEvent.Recorded) || e.B < 0 || e.B >= men || e.Frame >= source.FrameCount) continue;
                source.ReadFrame(e.Frame, now);
                float hard = Mathf.Clamp01(Mathf.Max(e.Impulse / 60f, e.Edge / 120f));
                if (hard < 0.08f) continue;
                Vector3 under = (now.Particle(e.B, P.LFoot) + now.Particle(e.B, P.RFoot)) * 0.5f;
                Vector3 from = e.A >= 0 && e.A < men ? now.Particle(e.A, P.Pelvis) : under;
                Vector3 away = new Vector3(under.x - from.x, 0f, under.z - from.z).normalized;
                for (int k = 0; k < Mathf.RoundToInt(d.Blow * (0.3f + hard)); k++)
                    Add(e.Frame * source.FrameSeconds + R() * 0.08f, new Vector3(under.x, 0.05f, under.z) + Round(0.3f), away * d.Throw * (0.3f + R()) + Round(0.6f) + Vector3.up * d.Rise * (0.6f + 2.2f * R()), 0.5f + 0.5f * hard, 0.8f + 0.5f * hard);
            }
            // the dust that hangs: wisps born round the fight's middle all through it, old before the last dies
            float end = source.FrameCount * source.FrameSeconds;
            if (middle.Count > 0)
                for (int k = 0; k < d.Hanging * Mathf.Max(1, Mathf.CeilToInt(end / 6f)); k++)
                {
                    float born = -6f + R() * (end + 6f);
                    Vector3 at = middle[Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0f, born) / dt), 0, middle.Count - 1)].at;
                    var p = new Puff
                    {
                        Born = born, Life = 6f + 4f * R(), Young = d.HangSize * (0.6f + 0.5f * R()), Old = d.HangSize * (1.1f + 0.7f * R()), Thick = d.HangThick * (0.5f + 0.5f * R()), Turn = R() * 6.2832f,
                        At = new Vector3(at.x, 0.25f + d.HangTall * R() * R(), at.z) + Round(d.HangRound), Way = new Vector3(0.12f + 0.1f * R(), 0.01f, 0.05f * (R() - 0.5f)),
                    };
                    _longest = Mathf.Max(_longest, p.Life);
                    _puffs.Add(p);
                }
            _puffs.Sort((a, b) => a.Born.CompareTo(b.Born));
        }

        /// <summary>Queue the dust as it is at the fight's second, seen from the camera, lit by the sun through the awning.</summary>
        public void Draw(float seconds, Camera camera, Light sun, ColosseumLook look)
        {
            Drawn = 0;
            if (_puffs.Count == 0 || camera == null) return;
            DustLook d = look.Dust;
            Transform eye = camera.transform;
            _order.Clear();
            for (int i = 0; i < _puffs.Count; i++)
            {
                Puff p = _puffs[i];
                if (p.Born > seconds) break;
                if (seconds - p.Born >= p.Life) continue;
                _order.Add((Vector3.Dot(Where(p, seconds - p.Born) - eye.position, eye.forward), i));
            }
            _order.Sort((a, b) => b.far.CompareTo(a.far));
            _points.Clear(); _uvs.Clear(); _colours.Clear(); _indices.Clear();
            Vector3 toSun = sun != null ? -sun.transform.forward : Vector3.up;
            ColosseumPlan plan = look.Plan;
            float sheet = (plan.MastY + plan.RimY) * 0.5f, mean = (plan.Rx + plan.Rz) * 0.5f;
            foreach ((float far, int index) in _order)
            {
                if (far < 0.25f) continue;
                Puff p = _puffs[index];
                float age = seconds - p.Born, u = age / p.Life;
                Vector3 at = Where(p, age);
                float size = Mathf.Lerp(p.Young, p.Old, Mathf.Sqrt(u));
                float alpha = p.Thick * Mathf.SmoothStep(0f, 1f, u / 0.08f) * Mathf.Pow(1f - u, 1.4f) * Mathf.Clamp01((far - 0.25f) / Mathf.Max(0.1f, d.Near)) * Mathf.Lerp(1f, d.HighThin, Mathf.SmoothStep(0.5f, 1.6f, at.y));
                // the sun on this puff: up its way to the awning's sheet, and what the awning lets through there
                Vector3 hit = toSun.y > 1e-3f ? at + toSun * ((sheet - at.y) / toSun.y) : at;
                float share = plan.ShareOf(hit.x, hit.z), turn = plan.AngleOf(hit.x, hit.z);
                float through = ColosseumGobo.Through(look, share, turn, 0.6f / Mathf.Max(0.5f, share * mean * Mathf.PI * 2f / plan.Sails), 0.6f / mean).x;
                float lit = Mathf.InverseLerp(look.SailShade, 1f, through);
                Color c = Color.Lerp(d.Shade, d.Lit, lit);
                c.a *= alpha;
                float cos = Mathf.Cos(p.Turn + age * 0.15f) * size * 0.5f, sin = Mathf.Sin(p.Turn + age * 0.15f) * size * 0.5f;
                Vector3 right = eye.right * cos + eye.up * sin, up = eye.up * cos - eye.right * sin;
                int first = _points.Count;
                _points.Add(at - right - up); _points.Add(at + right - up); _points.Add(at + right + up); _points.Add(at - right + up);
                _uvs.Add(new Vector2(0, 0)); _uvs.Add(new Vector2(1, 0)); _uvs.Add(new Vector2(1, 1)); _uvs.Add(new Vector2(0, 1));
                for (int k = 0; k < 4; k++) _colours.Add(c);
                _indices.Add(first); _indices.Add(first + 2); _indices.Add(first + 1); _indices.Add(first); _indices.Add(first + 3); _indices.Add(first + 2);
                Drawn++;
            }
            _mesh.Clear();
            if (Drawn == 0) return;
            _mesh.SetVertices(_points); _mesh.SetUVs(0, _uvs); _mesh.SetColors(_colours); _mesh.SetTriangles(_indices, 0);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            Graphics.DrawMesh(_mesh, Matrix4x4.identity, _material, 0, null, 0, null, ShadowCastingMode.Off, false);
        }

        // a puff's place at an age: thrown, slowed by the air, kept off the sand
        private static Vector3 Where(Puff p, float age)
        {
            const float drag = 1.6f;
            Vector3 at = p.At + p.Way * ((1f - Mathf.Exp(-age * drag)) / drag) + new Vector3(0.1f, 0.05f, 0.03f) * age;
            if (at.y < 0.03f) at.y = 0.03f;
            return at;
        }

        public void Destroy()
        {
            foreach (Object o in new Object[] { _mesh, _material, _texture }) if (o != null) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
            _puffs.Clear();
        }
    }
}
