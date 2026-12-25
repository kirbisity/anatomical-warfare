using System.Collections.Generic;
using UnityEngine;
using Light = UnityEngine.Light;
using UnityEngine.Rendering;
using Hacs.Sim;
using Hacs.Sim.Engine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// The page's small effects of a live duel that the frames alone do not give (slice V2), drawn in the world after the camera is placed, each by the page's own rule:
    ///   the sweat off a struck place (render.js showImpact and showSparks: pale drops thrown off the blow, falling, 0.6 s), from the look packet's blows;
    ///   the blood on the blade that drew it (weaponview.js bloodyBlade: where it met him, how much, how far it reaches along the steel; there for the rest of the bout);
    ///   the sun's glint off a blade's flat (weaponview.js bladeGlint, battlefx.js battleFxGlint: a star where the mirror line crosses the blade, one a blade);
    ///   with a man played, the mist off a blow he lands or takes (hitfeel.js puff, hitfeelview.js), and his art's gleam on the steel and its burst at contact
    ///   (artdrama.js gleam and burst, artdramaview.js: sparks off steel, blood off an edge that bit, dust off a man).
    /// What differs from the page: the blood on the blade is a thin unlit skin over the two flats (the page mixes it into the steel's own shading), and a blade's span is
    /// taken from the weapon's length (the page measures its blade's meshes).
    /// </summary>
    public sealed class LiveExtras
    {
        // (battlefx.js BATTLE_FX)
        public const float GlintSharpness = 0.1f, GlintBevel = 0.55f;
        /// <summary>A glint's star over the way to it (0.035 was a hand across at a few metres: a lamp, not a blade).</summary>
        public static float GlintSize = 0.014f;
        public const int MostGlints = 24, MostSweat = 60, MostMist = 6, MostDust = 10;
        // (hitfeelview.js HITFEEL_VIEW, artdramaview.js ARTDRAMA_VIEW)
        private static readonly Color MistColour = new Color32(0xcb, 0xc2, 0xb4, 0xff), DustColour = new Color32(0xbf, 0xb1, 0x9a, 0xff), SweatColour = new Color32(0xdf, 0xe9, 0xff, 0xff), GleamColour = new Color32(0xff, 0xf6, 0xe6, 0xff);
        private const float MistDrift = 0.45f, MistSwell = 1.8f, DustDrift = 0.9f, DustSwell = 2.2f, DustSeconds = 0.55f;

        private struct Drop { public Vector3 At, Velocity; public float Life, Radius; }
        private sealed class Mist { public Vector3 At, Velocity; public float Age, Life = 1f, Size, Opacity; public bool Dust, Live; }
        private sealed class Blood { public float At, Amount, Reach = 0.1f; }
        private struct Quad { public Vector3 At; public float Size, Turn; public Color Colour; }

        private readonly GameObject _root;
        private readonly Mesh _blend, _add, _blade;
        private readonly Material _blendMaterial, _addMaterial, _dotMaterial, _bladeMaterial;
        private readonly Texture2D _mistTexture, _starTexture, _dotTexture;
        private readonly MeshRenderer _dotRenderer;
        private readonly Mesh _dots;
        private readonly List<Drop> _sweat = new List<Drop>();
        private readonly List<Mist> _mists = new List<Mist>();
        private readonly Dictionary<int, Blood> _bladeBlood = new Dictionary<int, Blood>();
        private readonly List<Quad> _blendQuads = new List<Quad>(), _addQuads = new List<Quad>(), _dotQuads = new List<Quad>();
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<Color> _c = new List<Color>();
        private readonly List<int> _i = new List<int>();
        private readonly System.Random _random = new System.Random(20261206);
        private readonly Dictionary<string, (float from, float to, bool blade)> _spans = new Dictionary<string, (float, float, bool)>();
        private float _lastFight = float.NaN;
        private double _lastReal = double.NaN;
        // the art's gleam
        private bool _gleamOn;
        private int _gleamMan;
        private float _gleamAge, _gleamLife, _gleamSize;
        /// <summary>What was drawn last frame, and in all (the proof and the tests read them).</summary>
        public int SweatNow, GlintsNow, MistsNow, BloodyBlades;
        public int SweatThrown, GlintsSeen, MistsThrown, BladeBloods, Gleams, Bursts;
        public float GlintBrightest;
        public bool On = true;

        public LiveExtras(Transform parent)
        {
            _root = new GameObject("Live extras") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            // (hitFeelMistTexture: a radial fade, 0.9 at the centre, 0.35 at 45%, nothing at the rim)
            _mistTexture = ImpactFx.Bake(64, (x, y) => { float d = Mathf.Sqrt(x * x + y * y); return d < 0.45f ? Mathf.Lerp(0.9f, 0.35f, d / 0.45f) : Mathf.Lerp(0.35f, 0f, (d - 0.45f) / 0.55f); });
            // (battlefx.js: a bright point, four thin rays and a faint halo; artGleamTexture: a hot core and four thin rays)
            _starTexture = ImpactFx.Bake(128, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                float core = d < 0.45f ? (d < 0.1125f ? Mathf.Lerp(1f, 0.55f, d / 0.1125f) : Mathf.Lerp(0.55f, 0f, (d - 0.1125f) / 0.3375f)) : 0f;
                float rays = Mathf.Max(0f, 1f - Mathf.Abs(x)) * Mathf.Exp(-Mathf.Abs(y) * 60f) + Mathf.Max(0f, 1f - Mathf.Abs(y)) * Mathf.Exp(-Mathf.Abs(x) * 60f);
                return core + 0.95f * rays;
            });
            _dotTexture = ImpactFx.Bake(16, (x, y) => Mathf.Clamp01((1f - Mathf.Sqrt(x * x + y * y)) * 4f));
            _blendMaterial = ImpactFx.ParticleMaterial(_mistTexture, false, Color.white, true);
            _blendMaterial.renderQueue = 3005;
            _addMaterial = ImpactFx.ParticleMaterial(_starTexture, true, Color.white, true);
            _addMaterial.renderQueue = 3110;
            _dotMaterial = ImpactFx.ParticleMaterial(_dotTexture, false, Color.white, true);
            _dotMaterial.renderQueue = 3006;
            _bladeMaterial = ImpactFx.ParticleMaterial(Texture2D.whiteTexture, false, Color.white, true);
            _bladeMaterial.renderQueue = 2999;
            _blend = Make("mists", _blendMaterial, out _);
            _add = Make("glints", _addMaterial, out _);
            _dots = Make("sweat", _dotMaterial, out _dotRenderer);
            _blade = Make("blade blood", _bladeMaterial, out _);
        }

        private Mesh Make(string name, Material material, out MeshRenderer renderer)
        {
            var o = new GameObject("Live extras " + name) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_root.transform, false);
            var mesh = new Mesh { name = "live extras " + name, hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = o.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.allowOcclusionWhenDynamic = false;
            return mesh;
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            foreach (Object o in new Object[] { _blend, _add, _dots, _blade, _blendMaterial, _addMaterial, _dotMaterial, _bladeMaterial, _mistTexture, _starTexture, _dotTexture }) if (o != null) Object.Destroy(o);
        }

        private float R() => (float)_random.NextDouble();
        private static Vector3 J(float[] v) => new Vector3(v[0], v[1], SimDrawn.Z(v[2]));

        /// <summary>
        /// Each frame of a live bout, after the camera is placed: the blows and the felt results that have come are taken in, the drops and the mists aged (the sweat by the
        /// fight's own seconds, as main.js updateSpray(dt × speed); the mists and the gleam by the frame's real seconds, as hitFeelView.apply and artDramaView.apply), and all drawn.
        /// </summary>
        public void Update(BattleViewer viewer, LiveWatch live, Light sun, ImpactFx impact, System.Action<float[], float[], int, float> blood = null)
        {
            _root.SetActive(On);
            LiveJsFrames bout = live != null ? live.Shown : null;
            Camera camera = viewer != null ? viewer.ViewCamera : null;
            FrameBuffer drawn = viewer != null ? viewer.Drawn : null;
            if (!On || bout == null || camera == null || drawn == null) return;
            float fight = viewer.Playback.Time;
            double real = live.Now;
            float fightDt = float.IsNaN(_lastFight) ? 0f : Mathf.Clamp(fight - _lastFight, 0f, 0.25f);
            float realDt = double.IsNaN(_lastReal) || !viewer.Playback.Playing ? 0f : Mathf.Clamp((float)(real - _lastReal), 0f, 0.25f);
            _lastFight = fight; _lastReal = real;

            while (bout.Blows.Count > 0) Blow(bout.Blows.Dequeue(), bout, drawn);
            LiveFeel feel = live.Feel;
            while (feel.Puffs.Count > 0)
            {
                LiveFeel.Puff p = feel.Puffs.Dequeue();
                Mist m = Spare(false);
                m.At = J(p.Point); m.Velocity = J(p.Normal) * MistDrift; m.Age = 0; m.Life = (float)p.Seconds; m.Size = (float)p.Size; m.Opacity = (float)p.Opacity; m.Dust = false; m.Live = true;
                MistsThrown++;
            }
            while (feel.ArtFelts.Count > 0) Art(feel.ArtFelts.Dequeue(), impact, blood);

            _blendQuads.Clear(); _addQuads.Clear(); _dotQuads.Clear();
            Sweat(fightDt);
            Mists(realDt);
            Blades(bout, drawn, camera, sun, realDt);
            Fill(_blend, _blendQuads, camera);
            Fill(_add, _addQuads, camera);
            Fill(_dots, _dotQuads, camera);
        }

        /// <summary>A new bout: nothing of the last one's is left.</summary>
        public void Clear()
        {
            _sweat.Clear(); _bladeBlood.Clear(); _gleamOn = false;
            foreach (Mist m in _mists) m.Live = false;
            _lastFight = float.NaN; _lastReal = double.NaN;
        }

        // ---- a blow: the sweat off the struck place, the blood on the blade

        private void Blow(LookBlow b, LiveJsFrames bout, FrameBuffer drawn)
        {
            if (b.point == null || b.point.Length < 3) return;
            Vector3 where = J(b.point);
            // (render.js showSparks, the pale spray of showImpact: every drop the one sphere, a melee keeps a few at a time)
            int count = Mathf.Min(14, Mathf.Min(Mathf.FloorToInt((float)b.impulse / 2f + 0.5f), MostSweat - _sweat.Count));
            Vector3 normal = b.normal != null && b.normal.Length >= 3 ? J(b.normal) : Vector3.zero;
            for (int k = 0; k < count; k++)
            {
                Vector3 direction = -normal + new Vector3(R() - 0.5f, R() * 0.8f, R() - 0.5f);
                _sweat.Add(new Drop { At = where, Radius = 0.008f + R() * 0.006f, Life = 0.6f, Velocity = direction.normalized * (1.5f + R() * (float)b.speed * 0.35f) });
            }
            if (count > 0) SweatThrown += count;

            // (weaponview.js bloodyBlade: a landed blow whose edge or point went in, on the steel from where it met him toward the point, more with each wound)
            float amount = Mathf.Min(1f, (float)b.edge / 90f);
            if (!b.blade || amount < 0.04f || b.attacker < 0 || b.attacker >= drawn.FighterCount) return;
            if (!FrameFlags.HasMain(drawn.Flags[b.attacker]) || !WeaponPlacement.Weapon(drawn.MainArms, b.attacker * 9, out Matrix4x4 matrix)) return;
            float along = Vector3.Dot(where - (Vector3)matrix.GetColumn(3), ((Vector3)matrix.GetColumn(1)).normalized);
            if (!_bladeBlood.TryGetValue(b.attacker, out Blood blood)) { _bladeBlood[b.attacker] = blood = new Blood(); BladeBloods++; }
            blood.At = blood.Amount > 0 ? blood.At + (along - blood.At) * 0.5f : along;
            blood.Amount = Mathf.Min(1f, blood.Amount + 0.35f + amount);
            blood.Reach = Mathf.Min(0.6f, blood.Reach + 0.08f + 0.25f * amount);
        }

        private void Sweat(float dt)
        {
            for (int k = _sweat.Count - 1; k >= 0; k--)
            {
                Drop d = _sweat[k];
                d.Life -= dt;
                d.Velocity.y -= 9.81f * dt;
                d.At += d.Velocity * dt;
                if (d.Life <= 0f || d.At.y <= ShowcaseDirector.GroundAt(d.At)) { _sweat.RemoveAt(k); continue; }
                _sweat[k] = d;
                Color c = SweatColour; c.a = 0.85f * Mathf.Max(0f, d.Life / 0.6f);
                _dotQuads.Add(new Quad { At = d.At, Size = d.Radius * 2f, Colour = c });
            }
            SweatNow = _sweat.Count;
        }

        // ---- the mist off a struck place, the art's dust

        private Mist Spare(bool dust)
        {
            int most = dust ? MostDust : MostMist, have = 0;
            Mist oldest = null;
            foreach (Mist m in _mists)
            {
                if (m.Dust != dust && m.Live) continue;
                if (!m.Live) return m;
                have++;
                if (oldest == null || m.Age / m.Life > oldest.Age / oldest.Life) oldest = m;
            }
            if (have >= most && oldest != null) return oldest;
            var made = new Mist();
            _mists.Add(made);
            return made;
        }

        private void Mists(float dt)
        {
            int shown = 0;
            foreach (Mist m in _mists)
            {
                if (!m.Live) continue;
                m.Age += dt;
                float t = m.Age / m.Life;
                if (t >= 1f) { m.Live = false; continue; }
                m.At += m.Velocity * dt;
                m.Velocity *= Mathf.Exp(-dt * (m.Dust ? 4f : 6f));
                if (m.Dust) m.Velocity.y -= dt * 0.3f;
                float size = m.Size * (1f + (m.Dust ? DustSwell : MistSwell) * (1f - (1f - t) * (1f - t)));
                // (quickly in, slowly gone)
                Color c = m.Dust ? DustColour : MistColour;
                c.a = m.Opacity * Mathf.Min(1f, t / (m.Dust ? 0.06f : 0.08f)) * Mathf.Pow(1f - t, m.Dust ? 1.6f : 1.5f);
                _blendQuads.Add(new Quad { At = m.At, Size = size, Colour = c });
                shown++;
            }
            MistsNow = shown;
        }

        // ---- the art: its gleam on the steel, its burst at contact

        private void Art(LiveFeel.ArtFelt a, ImpactFx impact, System.Action<float[], float[], int, float> blood)
        {
            if (a.Start)
            {
                _gleamOn = true; _gleamMan = a.Fighter; _gleamAge = 0f; _gleamLife = (float)a.GleamSeconds; _gleamSize = (float)a.GleamSize;
                Gleams++;
                return;
            }
            Bursts++;
            Vector3 at = J(a.Point), normal = J(a.Normal);
            if (a.Sparks > 0 && impact != null) impact.Sparks(at, a.Sparks);
            if (a.Blood > 0) blood?.Invoke(a.Point, a.Normal, a.Blood, (float)a.BloodSpeed);
            for (int k = 0; k < a.Dust; k++)
            {
                Mist m = Spare(true);
                Vector3 spread = new Vector3(R() - 0.5f, R() * 0.6f - 0.1f, R() - 0.5f) * 0.8f;
                m.At = at; m.Velocity = (normal + spread).normalized * (DustDrift * (0.5f + R() * 0.8f) * (0.6f + (float)a.Strength));
                m.Age = 0f; m.Life = DustSeconds * (0.7f + R() * 0.6f); m.Size = (float)a.DustSize * (0.6f + R() * 0.6f); m.Opacity = Mathf.Min(0.65f, 0.35f + 0.3f * (float)a.Strength);
                m.Dust = true; m.Live = true;
            }
        }

        // ---- the blades: the sun's glint, the art's gleam, the blood

        private (float from, float to, bool blade) Span(WeaponInfo info)
        {
            if (_spans.TryGetValue(info.Kind, out var span)) return span;
            // (weaponview.js bladeSpan measures the blade's meshes from the grip; here the steel past the guard to the weapon's length, and none for a weapon that is shot)
            span = (info.Length * 0.14f, info.Length, info.Length > 0.3f);
            if (DressTables.Get(out Tables tables, out _))
            {
                try
                {
                    WeaponSpec w = tables.Weapons.Weapons[info.Kind];
                    if (w != null && w.Ranged == true) span.blade = false;
                }
                catch (System.Exception) { }
            }
            _spans[info.Kind] = span;
            return span;
        }

        private void Blades(LiveJsFrames bout, FrameBuffer drawn, Camera camera, Light sun, float realDt)
        {
            _v.Clear(); _c.Clear(); _i.Clear(); _uv.Clear();
            int glints = 0, bloody = 0;
            float brightest = 0f;
            Vector3 eye = camera.transform.position;
            bool gleamDrawn = false;
            if (_gleamOn) { _gleamAge += realDt; if (_gleamAge >= _gleamLife) _gleamOn = false; }
            for (int man = 0; man < drawn.FighterCount; man++)
            {
                byte flags = drawn.Flags[man];
                for (int off = 0; off < 2; off++)
                {
                    bool held = off == 1 ? FrameFlags.HasOff(flags) : FrameFlags.HasMain(flags);
                    if (!held) continue;
                    int kind = off == 1 ? drawn.OffKind[man] : drawn.MainKind[man];
                    if (kind < 0 || kind >= bout.Weapons.Count) continue;
                    var span = Span(bout.Weapons[kind]);
                    if (!span.blade || !WeaponPlacement.Weapon(off == 1 ? drawn.OffArms : drawn.MainArms, man * 9, out Matrix4x4 m)) continue;
                    Vector3 hand = m.GetColumn(3), flat = ((Vector3)m.GetColumn(0)).normalized, along = ((Vector3)m.GetColumn(1)).normalized, edge = ((Vector3)m.GetColumn(2)).normalized;
                    Vector3 from = hand + along * span.from, to = hand + along * span.to;
                    if (sun != null && sun.isActiveAndEnabled && glints < MostGlints && Glint(from, to, flat, edge, -sun.transform.forward, eye, out Vector3 at, out float strength))
                    {
                        // (glare is a size in the eye, not on the blade: drawn bigger the further off it is, and a hand's breadth toward the eye)
                        float distance = Vector3.Distance(at, eye);
                        at += (eye - at) * (0.03f / Mathf.Max(distance, 0.1f));
                        float brightness = Mathf.Min(2f, sun.intensity) * 0.8f * strength;
                        Color c = sun.color * brightness; c.a = 1f;
                        _addQuads.Add(new Quad { At = at, Size = Mathf.Min(0.14f, distance * GlintSize * (0.6f + strength)), Colour = c });
                        glints++;
                        brightest = Mathf.Max(brightest, strength);
                    }
                    if (off == 0 && _gleamOn && man == _gleamMan && !gleamDrawn)
                    {
                        // (artdramaview.js: on the steel two-thirds of the way out, where the light catches the flat; up quick, gone slower)
                        float t = _gleamAge / _gleamLife;
                        float swell = Mathf.Sin(Mathf.Min(1f, t / 0.3f) * Mathf.PI * 0.5f);
                        Color c = GleamColour * (Mathf.Min(1f, t / 0.08f) * Mathf.Pow(1f - t, 1.2f)); c.a = 1f;
                        _addQuads.Add(new Quad { At = Vector3.Lerp(from, to, 0.66f), Size = _gleamSize * (0.3f + 0.7f * swell), Turn = t * 0.6f, Colour = c });
                        gleamDrawn = true;
                    }
                    if (off == 0 && _bladeBlood.TryGetValue(man, out Blood blood) && blood.Amount > 0f)
                    {
                        BloodSkin(blood, hand, flat, along, edge, span.from, span.to, Mathf.Max(0.012f, bout.Weapons[kind].Radius));
                        bloody++;
                    }
                }
            }
            if (_gleamOn && !gleamDrawn) _gleamOn = false;
            GlintsNow = glints; GlintsSeen += glints; BloodyBlades = bloody;
            if (glints > 0) GlintBrightest = Mathf.Max(GlintBrightest, brightest);
            _blade.Clear();
            if (_v.Count > 0)
            {
                _blade.SetVertices(_v); _blade.SetColors(_c); _blade.SetUVs(0, _uv); _blade.SetTriangles(_i, 0, false);
                _blade.bounds = new UnityEngine.Bounds(Vector3.zero, Vector3.one * 4000f);
            }
        }

        /// <summary>
        /// battlefx.js battleFxGlint: where on a blade (base to tip, its flat's normal and its edge's way) the sun's mirror glint falls for this eye, and how strong (0..1);
        /// false for none. <paramref name="light"/> is the way to the sun.
        /// </summary>
        public static bool Glint(Vector3 from, Vector3 to, Vector3 flat, Vector3 edge, Vector3 light, Vector3 eye, out Vector3 at, out float strength)
        {
            at = from; strength = 0f;
            Vector3 along = to - from;
            float length = along.magnitude;
            if (length < 1e-4f) return false;
            along /= length;
            Vector3 sun = light.normalized;
            Vector3 Half(Vector3 point) => ((eye - point).normalized + sun).normalized;
            float g0 = Vector3.Dot(Half(from), along), g1 = Vector3.Dot(Half(to), along);
            // the mirror line crosses the blade where the half vector turns square to it; else the nearer end
            float share;
            if ((g0 <= 0 && g1 >= 0) || (g0 >= 0 && g1 <= 0)) share = Mathf.Abs(g0 - g1) < 1e-9f ? 0.5f : g0 / (g0 - g1);
            else share = Mathf.Abs(g0) < Mathf.Abs(g1) ? 0f : 1f;
            // not right at the very tip or the shoulder: the light catches the face
            share = Mathf.Min(0.92f, Mathf.Max(0.06f, share));
            at = from + (to - from) * share;
            Vector3 h = Half(at);
            float offLine = Vector3.Dot(h, along), onFlat = Mathf.Abs(Vector3.Dot(h, flat)), onEdge = Mathf.Abs(Vector3.Dot(h, edge));
            if (onFlat < 1e-3f) return false;
            // beyond the bevels' turn, no face of the blade looks that way
            float turn = onEdge / onFlat;
            float bevel = turn < GlintBevel ? 1f : Mathf.Exp(-Mathf.Pow((turn - GlintBevel) / 0.15f, 2f));
            strength = Mathf.Exp(-Mathf.Pow(offLine / GlintSharpness, 2f)) * bevel;
            return strength >= 0.04f;
        }

        /// <summary>weaponview.js bladeBloodMaterial's run of blood at a place on the blade (x across the flat's normal, y along, z across the edge; m from the grip): 0..1.</summary>
        public static float BladeWet(float at, float amount, float reach, float x, float y, float z)
        {
            float run = Mathf.Sin(y * 190f + Mathf.Sin(x * 900f + z * 700f) * 2f) * 0.5f + 0.5f;
            float a = reach * (0.45f + 0.4f * run), b = reach * (0.8f + 0.5f * run);
            float s = Mathf.Clamp01((Mathf.Abs(y - at) - a) / Mathf.Max(1e-6f, b - a));
            return amount * (1f - s * s * (3f - 2f * s)) * (0.55f + 0.45f * run);
        }

        // (the page mixes the steel's colour toward vec3(0.3, 0.012, 0.02) by 0.9 of the wetness and takes its metal away: here a skin of that colour over each flat)
        private static readonly Color BloodColour = new Color(0.3f, 0.012f, 0.02f).gamma * 0.55f;

        private void BloodSkin(Blood blood, Vector3 hand, Vector3 flat, Vector3 along, Vector3 edge, float from, float to, float half)
        {
            float y0 = Mathf.Max(from, blood.At - blood.Reach * 1.3f), y1 = Mathf.Min(to, blood.At + blood.Reach * 1.3f);
            if (y1 - y0 < 0.005f) return;
            int rows = Mathf.Clamp(Mathf.CeilToInt((y1 - y0) / 0.008f), 2, 160);
            const int across = 5;
            const float lift = 0.0045f;
            for (int face = 0; face < 2; face++)
            {
                float x = face == 0 ? lift : -lift;
                int first = _v.Count;
                for (int r = 0; r <= rows; r++)
                {
                    float y = Mathf.Lerp(y0, y1, r / (float)rows);
                    // (the blade narrows to its point over its last tenth)
                    float width = half * Mathf.Clamp01((to - y) / Mathf.Max(0.01f, (to - from) * 0.1f));
                    for (int k = 0; k < across; k++)
                    {
                        float z = Mathf.Lerp(-width, width, k / (float)(across - 1));
                        Color c = BloodColour; c.a = Mathf.Clamp01(BladeWet(blood.At, blood.Amount, blood.Reach, x, y, z) * 0.9f);
                        _v.Add(hand + flat * x + along * y + edge * z);
                        _c.Add(c);
                        _uv.Add(new Vector2(0.5f, 0.5f));
                    }
                }
                for (int r = 0; r < rows; r++)
                    for (int k = 0; k < across - 1; k++)
                    {
                        int a = first + r * across + k, b = a + 1, c2 = a + across, d = c2 + 1;
                        _i.Add(a); _i.Add(c2); _i.Add(b); _i.Add(b); _i.Add(c2); _i.Add(d);
                    }
            }
        }

        // ---- quads that face the camera

        private void Fill(Mesh mesh, List<Quad> quads, Camera camera)
        {
            mesh.Clear();
            if (quads.Count == 0) return;
            _v.Clear(); _c.Clear(); _i.Clear(); _uv.Clear();
            Transform t = camera.transform;
            foreach (Quad q in quads)
            {
                Vector3 right = t.right, up = t.up;
                if (q.Turn != 0f) { Quaternion turn = Quaternion.AngleAxis(q.Turn * Mathf.Rad2Deg, t.forward); right = turn * right; up = turn * up; }
                right *= q.Size * 0.5f; up *= q.Size * 0.5f;
                int n = _v.Count;
                _v.Add(q.At - right - up); _v.Add(q.At + right - up); _v.Add(q.At + right + up); _v.Add(q.At - right + up);
                _uv.Add(new Vector2(0, 0)); _uv.Add(new Vector2(1, 0)); _uv.Add(new Vector2(1, 1)); _uv.Add(new Vector2(0, 1));
                _c.Add(q.Colour); _c.Add(q.Colour); _c.Add(q.Colour); _c.Add(q.Colour);
                _i.Add(n); _i.Add(n + 1); _i.Add(n + 2); _i.Add(n); _i.Add(n + 2); _i.Add(n + 3);
            }
            mesh.SetVertices(_v); mesh.SetColors(_c); mesh.SetUVs(0, _uv); mesh.SetTriangles(_i, 0, false);
            mesh.bounds = new UnityEngine.Bounds(Vector3.zero, Vector3.one * 4000f);
        }
    }
}
