using System;
using System.Collections.Generic;
using Hacs.Sim;
using Unity.Collections;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// Every man's wetness (<see cref="WetRules"/>), kept by the frame and handed to the figures' shaders, and the water's answer to him: the drips off a soaked
    /// man, the rings, bow wave, spray and foam round a leg in water, and the wet prints of one who has left it. One mechanism for every place: the rain is the
    /// weather's (<c>_HacsRain</c>, read only), the water any ford of the place (<see cref="SplashFx"/>) and any surface a place names (<see cref="Waters"/>: a sea, a
    /// pool, a tide), a roof what the place says (<see cref="Roofed"/>).
    ///
    /// To the shaders (HacsWet.hlsl): a square of the ground round the camera, <see cref="Metres"/> wide in <see cref="Size"/> texels (_HacsWetField), each
    /// texel the nearest man's (rain soak, the wet line's height in the world, how wet under it, how smeared from lying). No renderer is told which man it draws:
    /// a figure's pixel reads the field where it stands, so his kit, his weapon, his shield and his horse are wet with him. Past the square a man has the rain
    /// soak everybody has (_HacsWetAll.x), which is right for rain and shows no line: lines and lying read near only.
    /// Drawing only. The simulation is not touched.
    /// </summary>
    public sealed class WetBook
    {
        public const int Size = 256;
        public const float Metres = 64f;
        /// <summary>Off: every man dry, no field, no drips (the setting, and the capture's "before").</summary>
        public static bool On = true;
        /// <summary>The rain soak a man standing in the open has now, 0..1: what a flag, a tent or anything else left out takes.</summary>
        public static float Soak { get; private set; }
        /// <summary>Forced for a proof (the live tuner's and -hacsKnob's Fx.WetBook.ForcedSoak=1): everybody's rain soak (under 0: the weather's), and water this deep over the ground wherever a man stands (m; under 0: none).</summary>
        public static float ForcedSoak = -1f, ForcedDepth = -1f;
        private float _told;
        private Vector4 _trace;
        private Vector3[] _fireAt = new Vector3[16];
        private float[] _fireReach = new float[16];
        private int _fireCount;
        /// <summary>The look, live (0: the shader's own): how dark soaked cloth is (of dry), soaked hide, the gloss of a film of water on steel, lacquer and skin, the beads' and runs' share.</summary>
        public static float ClothDark = 0f, HideDark = 0f, FilmGloss = 0f, Drops = 0f;
        /// <summary>The wet ground that stays on a man who has lain in it (linear) and how much of it (0: clean water); none of it in snow.</summary>
        public static Color Mud = new Color(0.060f, 0.045f, 0.032f, 0.45f);
        /// <summary>Water surfaces a place adds to its fords: each gives the surface's world y over a point, or -infinity where it has none (a sea, a tide pool).</summary>
        public static readonly List<Func<Vector3, float>> Waters = new List<Func<Vector3, float>>();
        /// <summary>Whether a point is under a roof (no rain falls on a man there). Null: the open sky everywhere.</summary>
        public static Func<Vector3, bool> Roofed;
        /// <summary>Live: how far a wet man is drawn dripping and wading with particles (m from the camera), the prints kept, a stamp's radius round each of a man's points (m).</summary>
        public static float Near = 40f, StampRadius = 0.5f;
        public const int MostPrints = 400;

        private static readonly int FieldId = Shader.PropertyToID("_HacsWetField"), BoxId = Shader.PropertyToID("_HacsWetBox"), AllId = Shader.PropertyToID("_HacsWetAll"),
            RainId = Shader.PropertyToID("_HacsRain"), LookId = Shader.PropertyToID("_HacsWetLook"), MudId = Shader.PropertyToID("_HacsWetMud");

        private WetMan[] _men = Array.Empty<WetMan>();
        private Vector3[] _was = Array.Empty<Vector3>();
        private float[] _owedDrip = Array.Empty<float>(), _owedRing = Array.Empty<float>(), _owedSpray = Array.Empty<float>(), _owedStep = Array.Empty<float>();
        private int[] _stepsOut = Array.Empty<int>();
        private float _last = float.NaN, _open;
        private Texture2D _field;
        private readonly ushort[] _texels = new ushort[Size * Size * 4];
        private readonly float[] _nearest = new float[Size * Size];
        private readonly List<int> _touched = new List<int>(4096);
        private bool _fieldShown, _fieldBlank;
        // (asleep: nobody wet, no rain, no water to stand in, nothing forced, no drop or print alive. Then nothing here runs but the test for the first drop)
        private bool _asleep;
        private readonly GameObject _root;
        private readonly Material _dropMaterial, _ringMaterial, _foamMaterial, _printMaterial;
        private readonly ParticleSystem _drips, _spray, _rings, _foam, _printMarks;
        private uint _seed = 1;

        /// <summary>Men wet at all, and particles alive: for the cost's report and the live tuner.</summary>
        public int Wet { get; private set; }
        public int Alive => _drips.particleCount + _spray.particleCount + _rings.particleCount + _foam.particleCount;
        public int Prints => _printMarks.particleCount;
        public Color Tint = new Color(0.78f, 0.82f, 0.84f, 1f);

        public WetBook(Transform parent)
        {
            _root = new GameObject("Wet men") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            _dropMaterial = ImpactFx.ParticleMaterial(FxParts.Soft(16), false, Color.white, true);
            _ringMaterial = ImpactFx.ParticleMaterial(FxParts.Ring(64), false, Color.white, true);
            _foamMaterial = ImpactFx.ParticleMaterial(FxParts.Soft(32), false, Color.white, true);
            _drips = FxParts.Make(_root.transform, "Drips", _dropMaterial, 1500, 1f, ParticleSystemRenderMode.Stretch);
            Stretch(_drips, 0.05f, 1.6f);
            FxParts.FadeOut(_drips, 0.8f);
            _spray = FxParts.Make(_root.transform, "Wading spray", _dropMaterial, 2500, 1f, ParticleSystemRenderMode.Stretch);
            Stretch(_spray, 0.04f, 1.2f);
            FxParts.FadeOut(_spray, 0.7f);
            _rings = FxParts.Make(_root.transform, "Wading rings", _ringMaterial, 800, 0f, ParticleSystemRenderMode.HorizontalBillboard);
            var grow = _rings.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.12f, 2.5f, 2.5f), new Keyframe(1f, 1f, 0.4f, 0.4f)));
            FxParts.FadeOut(_rings, 0.1f);
            _foam = FxParts.Make(_root.transform, "Wading foam", _foamMaterial, 800, 0f, ParticleSystemRenderMode.HorizontalBillboard);
            FxParts.FadeOut(_foam, 0.25f);
            // a wet sole's print: stone a stop darker where it stood (materials/wet-clothing NOTES: wet stone 0.55 to 0.7 of dry), fading as it dries
            _printMaterial = ImpactFx.ParticleMaterial(ImpactFx.Bake(32, Sole), false, Color.white, true);
            _printMarks = FxParts.Make(_root.transform, "Wet prints", _printMaterial, MostPrints, 0f, ParticleSystemRenderMode.HorizontalBillboard);
            FxParts.FadeOut(_printMarks, 0.35f);
            for (int i = 0; i < _nearest.Length; i++) _nearest[i] = float.PositiveInfinity;
            Hide();
        }

        /// <summary>A sole in its square (u across, v along, both -1..1): a ball and a heel, the waist between them narrower.</summary>
        private static float Sole(float u, float v)
        {
            float half = v > 0.1f ? 0.40f : v > -0.3f ? 0.26f : 0.30f;
            float end = Mathf.Clamp01((0.95f - Mathf.Abs(v)) / 0.2f);
            return Mathf.Clamp01((half - Mathf.Abs(u)) / 0.12f) * end;
        }

        private static void Stretch(ParticleSystem s, float velocity, float length)
        {
            var r = s.GetComponent<ParticleSystemRenderer>();
            r.velocityScale = velocity;
            r.lengthScale = length;
        }

        /// <summary>Man <paramref name="i"/>'s wetness now.</summary>
        public WetMan Of(int i) => i >= 0 && i < _men.Length ? _men[i] : default;

        /// <summary>The water's surface over a point (world y), by the place's fords and <see cref="Waters"/>; -infinity where none.</summary>
        public static float SurfaceAt(SplashFx fords, Vector3 p)
        {
            float y = fords != null && fords.On ? SplashRules.SurfaceAt(fords.All, p) : float.NegativeInfinity;
            for (int k = 0; k < Waters.Count; k++) y = Mathf.Max(y, Waters[k](p));
            return y;
        }

        /// <summary>
        /// Step to the fight's <paramref name="seconds"/> and show it. <paramref name="snow"/>: snow falling, 0..1 (it wets nobody; no mud stays on a man in it). <paramref name="groundWet"/>:
        /// the weather's ground wetness (uEnvWet.x). <paramref name="wind"/> 0..1. <paramref name="fires"/>: the place's fires and torches (a man within a fire's
        /// reach dries by it). <paramref name="bodies"/>: the men's cloth takes its weight from here (ClothSwing.Wet).
        /// </summary>
        public void Update(FrameBuffer drawn, float seconds, Camera camera, Func<Vector3, float> ground, float snow, float groundWet, float wind, IReadOnlyList<Light> fires,
            BodyRenderer bodies, SplashFx fords, float particles, Vector3? from = null)
        {
            if (!On || drawn == null || camera == null) { Hide(); _last = float.NaN; return; }
            int n = drawn.FighterCount;
            // (only rain and standing in water soak a man: falling snow and a damp ground do not, so a snow battle and one on wet ground open on dry men)
            float rain = Mathf.Clamp01(Shader.GetGlobalFloat(RainId));
            float dt = float.IsNaN(_last) ? -1f : seconds - _last;
            _last = seconds;
            if (_men.Length != n || dt < 0f || dt > 30f) { Open(drawn, n, rain, groundWet); dt = 0f; }
            // (the open sky's soak: what everybody past the field and every flag has)
            var sky = new WetMan { Top = _open };
            WetRules.Step(ref sky, dt, rain, 0f, 0f, false, 0f, 0f, wind);
            _open = sky.Top;
            bool waters = (fords != null && fords.On && fords.All.Count > 0) || Waters.Count > 0;
            // (dry must cost nothing: with nobody wet, no rain, no water in the place and nothing forced, no man is read, no field laid, no particle system stepped
            // or drawn, and the shaders' one switch is off; the first drop wakes it)
            bool forced = ForcedSoak >= 0f || ForcedDepth > 0f;
            if (!forced && !waters && rain <= 0f && _open <= 0.003f && Wet == 0 && (_asleep || Alive + Prints == 0))
            {
                if (!_asleep) { ClearField(); Hide(); _root.SetActive(false); _asleep = true; }
                return;
            }
            if (_asleep)
            {
                _asleep = false;
                _root.SetActive(true);
                for (int i = 0; i < n; i++) _was[i] = drawn.Particle(i, P.Pelvis);
            }
            Soak = ForcedSoak >= 0f ? ForcedSoak : _open;
            // (a dry man in a place with water, while nothing falls: only asked whether water stands over his feet)
            bool calm = !forced && rain <= 0f && Soak <= 0.003f;

            // (from: where the picture is taken from when that is not yet where the camera stands; a held still's eye is set on the camera after this)
            Vector3 eye = from ?? camera.transform.position;
            float texel = Metres / Size;
            var corner = new Vector2(Mathf.Floor((eye.x - Metres * 0.5f) / texel) * texel, Mathf.Floor((eye.z - Metres * 0.5f) / texel) * texel);
            ClearField();
            // (the fires are read once a frame, and only when somebody was wet the frame before)
            bool wetBefore = Wet > 0;
            int wet = 0;
            Step(_drips, dt); Step(_spray, dt); Step(_rings, dt); Step(_foam, dt); Step(_printMarks, dt);
            if (rain > 0.05f && _printMarks.particleCount > 0) _printMarks.Clear();
            _fireCount = 0;
            if (fires != null && wetBefore)
                for (int k = 0; k < fires.Count; k++)
                {
                    Light fire = fires[k];
                    if (fire == null || !fire.isActiveAndEnabled) continue;
                    if (_fireCount == _fireAt.Length) { Array.Resize(ref _fireAt, _fireCount * 2); Array.Resize(ref _fireReach, _fireCount * 2); }
                    _fireAt[_fireCount] = fire.transform.position;
                    _fireReach[_fireCount++] = Mathf.Max(1.5f, 0.35f * fire.range);
                }
            for (int i = 0; i < n; i++)
            {
                byte flags = drawn.Flags[i];
                Vector3 pelvis = drawn.Particle(i, P.Pelvis), left = drawn.Particle(i, P.LFoot), right = drawn.Particle(i, P.RFoot);
                if (calm && _men[i].Top <= 0f && _men[i].Low <= 0f && _men[i].Lain <= 0f && _stepsOut[i] >= 24
                    && (!waters || SurfaceAt(fords, pelvis) <= Mathf.Min(pelvis.y, Mathf.Min(left.y, right.y)) - 0.15f))
                {
                    _was[i] = pelvis;
                    continue;
                }
                Vector3 head = drawn.Particle(i, P.Head);
                float floor = ground != null ? ground(pelvis) : Mathf.Min(left.y, right.y);
                bool mounted = FrameFlags.Mounted(flags);
                bool lying = !mounted && (FrameFlags.State(flags) != FrameFlags.Up || pelvis.y - floor < 0.4f);
                Vector3 moved = pelvis - _was[i];
                moved.y = 0f;
                _was[i] = pelvis;
                float speed = dt > 1e-4f ? Mathf.Min(12f, moved.magnitude / dt) : 0f;
                float surface = waters ? SurfaceAt(fords, pelvis) : float.NegativeInfinity;
                if (ForcedDepth > 0f) surface = Mathf.Max(surface, floor + ForcedDepth);
                // (a rider's legs hang a metre over his horse's feet)
                float soles = mounted ? Mathf.Min(left.y, right.y) : floor;
                float depth = Mathf.Max(0f, surface - soles);
                if (i == 0) _trace = new Vector4(floor, surface, Mathf.Min(left.y, right.y), head.y);
                // (a fire only dries: asked for the men who are wet, of the fires read once above)
                float heat = 0f;
                if (_fireCount > 0 && dt > 0f && _men[i].Most > 0.003f)
                    for (int k = 0; k < _fireCount; k++)
                        heat = Mathf.Max(heat, Mathf.Clamp01(1.4f - (_fireAt[k] - pelvis).magnitude / _fireReach[k]));
                float falls = rain > 0f && Roofed != null && Roofed(head) ? 0f : rain;
                WetMan m = _men[i];
                // (a proof's forced water on a held, paused fight: the clock stands, so the men are stepped as if half a second passed each frame)
                WetRules.Step(ref m, dt <= 0f && ForcedDepth > 0f ? 0.5f : dt, falls, depth, speed, lying, Mathf.Max(falls > 0f ? groundWet : 0f, depth > 0f ? 1f : 0f), heat, wind);
                if (ForcedSoak >= 0f) m.Top = ForcedSoak;
                _men[i] = m;
                ClothSwing sway = bodies != null ? bodies.SwayOf(i) : null;
                if (sway != null) sway.Wet = m.Most;
                bool any = m.Top > 0.003f || m.Low > 0.003f || m.Lain > 0.003f;
                if (any) wet++;
                // (into the field: the nearest man's values at each texel round his head, hips and feet; a dry man too, where he stands by a wet one or under a roof in rain)
                if (any || Soak > 0.003f)
                {
                    var value = new Vector4(m.Top, floor + (m.Low > 0f ? m.Line : -100f), m.Low, m.Lain);
                    Stamp(corner, texel, pelvis, value); Stamp(corner, texel, head, value); Stamp(corner, texel, left, value); Stamp(corner, texel, right, value);
                }
                if (dt <= 0f || (pelvis - eye).sqrMagnitude > Near * Near) { _stepsOut[i] = depth > 0.01f ? 0 : 99; continue; }
                Drip(i, m, dt, pelvis, head, floor, surface, particles);
                if (depth > 0.01f && !lying) { Wade(i, dt, depth, speed, moved, left, right, surface, particles); _stepsOut[i] = 0; _owedStep[i] = 0f; }
                else if (!mounted && !lying && _stepsOut[i] < 24 && groundWet < 0.5f) Print(i, m, seconds, moved, left, right, floor);
            }
            // (a proof's trace, once a second: the forced values as they arrive in the men and the field)
            if ((ForcedDepth > 0f || ForcedSoak >= 0f) && n > 0 && Time.unscaledTime - _told > 1f)
            {
                _told = Time.unscaledTime;
                Debug.Log($"[wet] forced soak {ForcedSoak:0.##} depth {ForcedDepth:0.##}: {n} men, {wet} wet, dt {dt:0.###}; man 0 top {_men[0].Top:0.##} low {_men[0].Low:0.##} line {_men[0].Line:0.##} m; field texels {_touched.Count}; eye {eye.x:0.#},{eye.y:0.#},{eye.z:0.#}, man 0 at {_was[0].x:0.#},{_was[0].z:0.#}, corner {corner.x:0.#},{corner.y:0.#}; man 0 heights: ground {_trace.x:0.##}, water {_trace.y:0.##}, wet to {_trace.x + _men[0].Line:0.##}, feet {_trace.z:0.##}, pelvis {_was[0].y:0.##}, head {_trace.w:0.##}");
            }
            Wet = wet;
            ShowField(corner, wet > 0 || Soak > 0.003f, rain, seconds, snow);
        }

        private void Open(FrameBuffer drawn, int n, float rain, float groundWet)
        {
            // a fight opening in rain opens on men who have stood in it a little while: head, shoulders, backs and thigh fronts wet, the rest to follow as they fight
            float top = rain > 0f ? Opened(rain) : 0f;
            _men = new WetMan[n]; _was = new Vector3[n]; _owedDrip = new float[n]; _owedRing = new float[n]; _owedSpray = new float[n]; _owedStep = new float[n]; _stepsOut = new int[n];
            for (int i = 0; i < n; i++) { _men[i].Top = top; _was[i] = drawn.Particle(i, P.Pelvis); _stepsOut[i] = 99; }
            _open = top;
            Wet = top > 0f ? n : 0;
            _drips.Clear(); _spray.Clear(); _rings.Clear(); _foam.Clear(); _printMarks.Clear();
        }

        /// <summary>How wet the rain has made a man when the fight opens (1 is wet through: no dry cloth was left on him for the wet to be seen against).</summary>
        public static float Opened(float rain) => Mathf.Clamp01(0.3f + 0.35f * rain);

        private static void Step(ParticleSystem s, float dt) { if (dt > 0f && s.particleCount > 0) s.Simulate(Mathf.Min(dt, 0.5f), false, false, false); }

        private float R() { _seed = _seed * 1664525u + 1013904223u; return (_seed >> 8) * (1f / 16777216f); }

        // ---- the field

        private void ClearField()
        {
            for (int k = 0; k < _touched.Count; k++)
            {
                int at = _touched[k];
                _nearest[at] = float.PositiveInfinity;
                _texels[at * 4] = 0; _texels[at * 4 + 1] = 0; _texels[at * 4 + 2] = 0; _texels[at * 4 + 3] = 0;
            }
            _touched.Clear();
        }

        private void Stamp(Vector2 corner, float texel, Vector3 p, Vector4 value)
        {
            float fx = (p.x - corner.x) / texel - 0.5f, fz = (p.z - corner.y) / texel - 0.5f;
            int reach = Mathf.CeilToInt(StampRadius / texel);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(fx) - reach), x1 = Mathf.Min(Size - 1, Mathf.CeilToInt(fx) + reach), z0 = Mathf.Max(0, Mathf.FloorToInt(fz) - reach), z1 = Mathf.Min(Size - 1, Mathf.CeilToInt(fz) + reach);
            if (x0 > x1 || z0 > z1) return;
            float most = StampRadius / texel + 0.75f;
            ushort r = Mathf.FloatToHalf(value.x), g = Mathf.FloatToHalf(value.y), b = Mathf.FloatToHalf(value.z), a = Mathf.FloatToHalf(value.w);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float away = (x - fx) * (x - fx) + (z - fz) * (z - fz);
                    if (away > most * most) continue;
                    int at = z * Size + x;
                    if (float.IsPositiveInfinity(_nearest[at])) _touched.Add(at);
                    else if (away >= _nearest[at]) continue;
                    _nearest[at] = away;
                    // (alpha's sign bit is free: 1 + lain marks a texel a man holds, 0 one nobody does, which takes everybody's soak)
                    _texels[at * 4] = r; _texels[at * 4 + 1] = g; _texels[at * 4 + 2] = b; _texels[at * 4 + 3] = Mathf.FloatToHalf(1f + value.w);
                }
        }

        private void ShowField(Vector2 corner, bool any, float rain, float seconds, float snow)
        {
            Shader.SetGlobalVector(LookId, new Vector4(ClothDark, HideDark, FilmGloss, Drops));
            Shader.SetGlobalVector(MudId, new Vector4(Mud.r, Mud.g, Mud.b, snow > 0.05f || Shader.GetGlobalVector(global::Hacs.Viewer.Env.EnvGlobals.Wet).y > 0.2f ? 0f : Mud.a));
            Shader.SetGlobalVector(AllId, new Vector4(Soak, Mathf.Clamp01(rain), seconds, any ? 1f : 0f));
            if (!any && _fieldBlank && _fieldShown) { Shader.SetGlobalVector(BoxId, new Vector4(corner.x, corner.y, 1f / Metres, 0f)); return; }
            if (_field == null)
            {
                _field = new Texture2D(Size, Size, TextureFormat.RGBAHalf, false, true) { name = "Wet field", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            }
            _field.SetPixelData(_texels, 0);
            _field.Apply(false, false);
            _fieldBlank = _touched.Count == 0;
            _fieldShown = true;
            Shader.SetGlobalTexture(FieldId, _field);
            Shader.SetGlobalVector(BoxId, new Vector4(corner.x, corner.y, 1f / Metres, any ? 1f : 0f));
        }

        /// <summary>Everything off the screen: dry men, no field.</summary>
        public void Hide()
        {
            Shader.SetGlobalVector(BoxId, Vector4.zero);
            Shader.SetGlobalVector(AllId, Vector4.zero);
            Soak = 0f;
            Wet = 0;
        }

        // ---- the water's answer

        private void Drip(int i, in WetMan m, float dt, Vector3 pelvis, Vector3 head, float floor, float surface, float particles)
        {
            float rate = WetRules.DripsASecond(m, particles);
            if (rate <= 0f) { _owedDrip[i] = 0f; return; }
            _owedDrip[i] += rate * dt;
            while (_owedDrip[i] >= 1f)
            {
                _owedDrip[i] -= 1f;
                // from the hem (a little under the hips, round him), the elbows and the chin: mostly the hem
                float turn = R() * 6.2832f, out_ = 0.16f + 0.1f * R();
                bool high = R() < 0.25f;
                Vector3 from = high ? Vector3.Lerp(pelvis, head, 0.55f + 0.4f * R()) : pelvis;
                var at = new Vector3(from.x + Mathf.Cos(turn) * out_, Mathf.Max(floor + 0.05f, from.y - (high ? 0.05f : 0.12f + 0.25f * R())), from.z + Mathf.Sin(turn) * out_);
                float down = Mathf.Max(0.05f, at.y - Mathf.Max(floor, surface));
                _drips.Emit(new ParticleSystem.EmitParams
                {
                    position = at, velocity = new Vector3(0f, -0.3f, 0f), startLifetime = Mathf.Sqrt(2f * down / 9.81f) + 0.02f, startSize = 0.012f + 0.008f * R(),
                    startColor = new Color(Tint.r, Tint.g, Tint.b, 0.7f),
                }, 1);
            }
        }

        private void Wade(int i, float dt, float depth, float speed, Vector3 moved, Vector3 left, Vector3 right, float surface, float particles)
        {
            WetRules.Wade w = WetRules.WadeOf(depth, speed);
            Vector3 way = moved.sqrMagnitude > 1e-8f ? moved.normalized : Vector3.zero;
            float share = Mathf.Clamp(particles, 0.25f, 1f);
            _owedRing[i] += w.Rings * dt;
            while (_owedRing[i] >= 1f)
            {
                _owedRing[i] -= 1f;
                // a ring from each leg in turn: left behind as he goes on, they spread into his wake
                Vector3 leg = R() < 0.5f ? left : right;
                _rings.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(leg.x, surface + 0.006f, leg.z), startSize = w.RingSize * 2f * (0.8f + 0.4f * R()), startLifetime = 1.4f + 1.2f * Mathf.Clamp01(depth / 0.5f),
                    startColor = new Color(Tint.r * 0.85f, Tint.g * 0.87f, Tint.b * 0.9f, 0.16f + 0.14f * w.Wake), rotation = R() * 6.28f,
                }, 1);
                if (w.Foam > 0.05f)
                    _foam.Emit(new ParticleSystem.EmitParams
                    {
                        // (the bow wave's white water: at the leg's front, by the height the water climbs it)
                        position = new Vector3(leg.x + way.x * 0.12f + (R() - 0.5f) * 0.2f, surface + 0.008f, leg.z + way.z * 0.12f + (R() - 0.5f) * 0.2f),
                        startSize = (0.25f + 2.5f * w.Bow) * (0.6f + 0.8f * R()), startLifetime = 0.8f + 1.4f * w.Foam, rotation = R() * 6.28f,
                        startColor = new Color(0.88f, 0.9f, 0.9f, 0.10f + 0.22f * w.Foam),
                    }, 1);
            }
            _owedSpray[i] += w.Drops * share * dt;
            while (_owedSpray[i] >= 1f)
            {
                _owedSpray[i] -= 1f;
                // thrown ahead and out to the sides of the leg, as high as the speed's head and a little more
                Vector3 leg = R() < 0.5f ? left : right;
                float side = (R() - 0.5f) * 2f, up = Mathf.Sqrt(2f * 9.81f * (0.08f + w.Bow)) * (0.5f + 0.7f * R());
                var across = new Vector3(-way.z, 0f, way.x);
                Vector3 v = way * (w.DropSpeed * (0.4f + 0.6f * R())) + across * (side * 0.9f * w.DropSpeed) + Vector3.up * up;
                _spray.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(leg.x, surface + 0.01f, leg.z), velocity = v, startLifetime = 2f * up / 9.81f + 0.03f, startSize = 0.016f + 0.02f * R(),
                    startColor = new Color(Tint.r, Tint.g, Tint.b, 0.8f),
                }, 1);
            }
        }

        private void Print(int i, in WetMan m, float seconds, Vector3 moved, Vector3 left, Vector3 right, float floor)
        {
            // a step every 0.7 m of his going: the foot nearer the ground leaves the print
            _owedStep[i] += moved.magnitude;
            if (_owedStep[i] < 0.7f) return;
            _owedStep[i] = 0f;
            float strong = WetRules.PrintOf(_stepsOut[i]++, Mathf.Max(m.Drip, m.Low * Mathf.Clamp01(m.Line / 0.3f)));
            if (strong <= 0.02f) { _stepsOut[i] = 99; return; }
            Vector3 foot = left.y < right.y ? left : right;
            float turn = moved.sqrMagnitude > 1e-8f ? Mathf.Atan2(moved.x, moved.z) : 0f;
            _printMarks.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(foot.x, floor + 0.006f, foot.z), startSize = 0.30f, startLifetime = WetRules.PrintSeconds * (0.5f + 0.5f * strong), rotation = turn * Mathf.Rad2Deg,
                startColor = new Color(0.03f, 0.03f, 0.035f, 0.42f * strong),
            }, 1);
        }

        public void Clear()
        {
            _last = float.NaN;
            _drips.Clear(); _spray.Clear(); _rings.Clear(); _foam.Clear(); _printMarks.Clear();
            Hide();
        }

        public void Destroy()
        {
            Hide();
            FxParts.Lose(_dropMaterial); FxParts.Lose(_ringMaterial); FxParts.Lose(_foamMaterial); FxParts.Lose(_printMaterial);
            if (_field != null) UnityEngine.Object.DestroyImmediate(_field);
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
        }
    }
}
