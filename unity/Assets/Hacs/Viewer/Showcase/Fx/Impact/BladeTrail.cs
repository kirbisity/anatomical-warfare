using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Bounds = UnityEngine.Bounds;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// The blade's streak (slice FX-A; src/combatfx.js sample, fill and HITFEEL.trail): the outer part of each of the two men's blades swept through the last 0.13 s of the fight,
    /// lit only where the tip moved faster than 6 m/s and in full past 14, pale steel, added to the picture. One mesh, rebuilt each frame. Stateless to a seek: the samples are
    /// read from the record's frames in the window, not kept from the frames drawn before.
    /// </summary>
    public sealed class BladeTrail
    {
        private struct Sample { public Vector3 Hand, Dir; public float Time, Speed; }

        private sealed class Slot
        {
            public int Man;
            public bool Off;
            public float Length, StrikeFrom, Handle;
            public readonly List<Sample> Samples = new List<Sample>();
            public Vector3 Tip;
            public bool Seen;
        }

        private readonly IFrameSource _source;
        private readonly FrameBuffer _buffer;
        // (round 11: what the slots read of the window's recorded frames, kept, so each frame decodes only the frame new to the window, forward from the
        // last: re-reading the whole window, back to a keyframe, cost 2.4 ms a frame at 500 men. A live source is read as before.)
        private const int Kept = 16;
        private struct Seen { public bool In; public byte Flags; public int Kind; public float T0, T1, T2, P0, P1, P2; }
        private readonly Seen[,] _seen = new Seen[Kept, 4];
        private readonly int[] _seenFrame = new int[Kept];
        /// <summary>The trails' mesh as last laid (the tests read it).</summary>
        public Mesh Mesh => _mesh;
        private readonly GameObject _object;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly Slot[] _slots;
        private readonly float _boost;
        private readonly List<Vector3> _positions = new List<Vector3>();
        private readonly List<Color> _colours = new List<Color>();
        private readonly List<int> _indices = new List<int>();
        /// <summary>Quads laid last frame (the most lit of them, for the log).</summary>
        public int Shown;
        public float Brightest;
        /// <summary>The player's Blade trails level (combatfx.js trails: none at 0, else each streak's light by `Math.min(2, level('trail'))`); 1 as tuned.</summary>
        public float Amount = 1f;

        public BladeTrail(Transform parent, IFrameSource source, ImpactPlan plan, int a, int b, float boost)
        {
            _source = source;
            _buffer = source.CreateBuffer();
            for (int k = 0; k < Kept; k++) _seenFrame[k] = -1;
            _boost = boost;
            _slots = new Slot[4];
            int n = 0;
            foreach (int man in new[] { a, b })
                for (int off = 0; off < 2; off++) _slots[n++] = new Slot { Man = man, Off = off == 1 };
            _object = new GameObject("Blade trails") { hideFlags = HideFlags.DontSave };
            _object.transform.SetParent(parent, false);
            _mesh = new Mesh { name = "blade trails", hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = _object.AddComponent<MeshRenderer>();
            _material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { hideFlags = HideFlags.DontSave };
            _material.SetFloat("_Surface", 1);
            _material.SetFloat("_Blend", 2);
            _material.SetFloat("_SrcBlend", (float)BlendMode.One);
            _material.SetFloat("_DstBlend", (float)BlendMode.One);
            _material.SetFloat("_ZWrite", 0);
            _material.SetFloat("_Cull", 0);
            _material.SetOverrideTag("RenderType", "Transparent");
            _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _material.EnableKeyword("_BLENDMODE_ADD");
            _material.renderQueue = 3105;
            _material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            _material.SetColor("_BaseColor", Color.white);
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.allowOcclusionWhenDynamic = false;
        }

        public void Destroy()
        {
            if (_object != null) Object.DestroyImmediate(_object);
            if (_mesh != null) Object.DestroyImmediate(_mesh);
            if (_material != null) Object.DestroyImmediate(_material);
        }

        /// <summary>The trail of every slot at fight second <paramref name="now"/>, <paramref name="drawn"/> the frame drawn there.</summary>
        public void Update(float now, FrameBuffer drawn)
        {
            _positions.Clear(); _colours.Clear(); _indices.Clear();
            Shown = 0; Brightest = 0f;
            if (Amount <= 0f)
            {
                _mesh.Clear();
                _object.SetActive(false);
                return;
            }
            float fs = _source.FrameSeconds;
            int first = Mathf.Max(0, Mathf.CeilToInt((now - ImpactRules.TrailSeconds) / fs) - 1);
            int last = Mathf.Min(_source.FrameCount - 1, Mathf.FloorToInt(now / fs - 1e-4f));
            foreach (Slot s in _slots) { s.Samples.Clear(); s.Seen = false; }
            for (int f = first; f <= last; f++)
            {
                if (_source.Live) { _source.ReadFrame(f, _buffer); foreach (Slot s in _slots) Take(s, _buffer, f * fs); continue; }
                int k = f % Kept;
                if (_seenFrame[k] != f)
                {
                    _source.ReadFrame(f, _buffer);
                    for (int i = 0; i < _slots.Length; i++) _seen[k, i] = SeenOf(_slots[i], _buffer);
                    _seenFrame[k] = f;
                }
                for (int i = 0; i < _slots.Length; i++) Take(_slots[i], in _seen[k, i], f * fs);
            }
            if (drawn != null) foreach (Slot s in _slots) Take(s, drawn, now);
            foreach (Slot s in _slots) Fill(s, now);
            _mesh.Clear();
            if (_positions.Count >= 4)
            {
                _mesh.SetVertices(_positions);
                _mesh.SetColors(_colours);
                _mesh.SetTriangles(_indices, 0, false);
                _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            }
            _object.SetActive(_positions.Count >= 4);
        }

        /// <summary>combatfx.js sample: where the hand was, how the blade lay, when, and how fast the tip was going; the frames between laid in for a blade fast enough to show.</summary>
        /// <summary>What slot <paramref name="s"/> reads of <paramref name="frame"/>: its man's flags, weapon kind and blade line.</summary>
        private static Seen SeenOf(Slot s, FrameBuffer frame)
        {
            int man = s.Man;
            if (man < 0 || man >= frame.FighterCount) return default;
            float[] w = s.Off ? frame.Off : frame.Main;
            return new Seen
            {
                In = true, Flags = frame.Flags[man], Kind = s.Off ? frame.OffKind[man] : frame.MainKind[man],
                T0 = w[man * 6], T1 = w[man * 6 + 1], T2 = w[man * 6 + 2], P0 = w[man * 6 + 3], P1 = w[man * 6 + 4], P2 = w[man * 6 + 5],
            };
        }

        private void Take(Slot s, FrameBuffer frame, float time) => Take(s, SeenOf(s, frame), time);

        private void Take(Slot s, in Seen seen, float time)
        {
            if (!seen.In) return;
            byte flags = seen.Flags;
            if (FrameFlags.State(flags) == FrameFlags.Out) { s.Samples.Clear(); return; }
            bool held = s.Off ? FrameFlags.HasOff(flags) : FrameFlags.HasMain(flags);
            if (!held) { s.Samples.Clear(); s.Seen = false; return; }
            int kind = seen.Kind;
            if (kind >= _source.Weapons.Count) return;
            Measure(s, _source.Weapons[kind]);
            if (s.Length <= 0f) return;
            Vector3 tail = new Vector3(seen.T0, seen.T1, seen.T2), tip = new Vector3(seen.P0, seen.P1, seen.P2);
            Vector3 dir = tip - tail;
            if (dir.sqrMagnitude < 1e-8f) return;
            dir.Normalize();
            // the recorded tail is the grip less the handle; the page's hand is the grip, and its tip the hand + dir * length
            Vector3 hand = tail + dir * s.Handle;
            Vector3 reach = hand + dir * s.Length;
            List<Sample> list = s.Samples;
            if (s.Seen && list.Count > 0)
            {
                Sample before = list[list.Count - 1];
                float dt = time - before.Time;
                if (dt < 0f) list.Clear();
                else if (!(dt > 1e-5f)) return;
                if (list.Count > 0)
                {
                    float moved = (reach - s.Tip).magnitude;
                    float speed = moved / dt;
                    // a blade that jumped (a new bout, a man placed): no streak across the jump
                    if (moved > 3f || dt > 0.25f) list.Clear();
                    else
                    {
                        int steps = speed > ImpactRules.TrailFrom * 0.5f ? ImpactRules.TrailSteps : 1;
                        for (int step = 1; step <= steps; step++)
                        {
                            float u = step / (float)steps;
                            Put(list, Vector3.Lerp(before.Hand, hand, u), Vector3.Lerp(before.Dir, dir, u), before.Time + dt * u, speed);
                        }
                    }
                }
            }
            if (list.Count == 0) Put(list, hand, dir, time, 0f);
            s.Tip = reach;
            s.Seen = true;
        }

        private static void Put(List<Sample> list, Vector3 hand, Vector3 dir, float time, float speed)
        {
            if (list.Count >= ImpactRules.TrailSamples) list.RemoveAt(0);
            list.Add(new Sample { Hand = hand, Dir = dir.normalized, Time = time, Speed = speed });
        }

        private readonly Dictionary<string, (float strikeFrom, float handle, bool ranged)> _specs = new Dictionary<string, (float, float, bool)>();

        private void Measure(Slot s, WeaponInfo info)
        {
            if (!_specs.TryGetValue(info.Kind, out var spec))
            {
                spec = (info.Length * 0.3f, 0.12f, false);
                if (DressTables.Get(out Tables tables, out _))
                {
                    try
                    {
                        WeaponSpec w = tables.Weapons.Weapons[info.Kind];
                        if (w != null) spec = ((float)(w.StrikeFrom ?? info.Length * 0.3f), (float)(w.Handle ?? 0.12f), w.Ranged == true);
                    }
                    catch (System.Exception) { }
                }
                _specs[info.Kind] = spec;
            }
            // (a standard is no blade: its staff left a pale sheet as long as itself before its own cloth)
            s.Length = spec.ranged || System.Array.IndexOf(StandardCloths.Kinds, info.Kind) >= 0 ? 0f : info.Length;
            s.StrikeFrom = spec.strikeFrom;
            s.Handle = spec.handle;
        }

        /// <summary>combatfx.js fill: the streak from the blade's inner part to its tip, lit by how fresh and how fast, the inner edge dark.</summary>
        private void Fill(Slot s, float now)
        {
            List<Sample> list = s.Samples;
            int gone = 0;
            while (gone < list.Count - 1 && now - list[gone].Time > ImpactRules.TrailSeconds) gone++;
            if (gone > 0) list.RemoveRange(0, gone);
            if (list.Count < 2 || s.Length <= 0f) return;
            float near = s.StrikeFrom + (s.Length - s.StrikeFrom) * ImpactRules.TrailInner, far = s.Length;
            float peak = 0f;
            int baseIndex = _positions.Count;
            for (int i = 0; i < list.Count; i++)
            {
                Sample m = list[i];
                float fresh = Mathf.Clamp01(1f - (now - m.Time) / ImpactRules.TrailSeconds);
                float fast = Mathf.Clamp01((m.Speed - ImpactRules.TrailFrom) / (ImpactRules.TrailFull - ImpactRules.TrailFrom));
                float lit = ImpactRules.TrailPeak * Mathf.Min(2f, Amount) * Mathf.Pow(fresh, 1.5f) * fast * fast * (3f - 2f * fast);
                peak = Mathf.Max(peak, lit);
                _positions.Add(m.Hand + m.Dir * near);
                _positions.Add(m.Hand + m.Dir * far);
                Color c = ImpactRules.TrailColour * (lit * _boost);
                _colours.Add(Color.black);
                _colours.Add(new Color(c.r, c.g, c.b, 1f));
            }
            if (!(peak > 0.004f))
            {
                _positions.RemoveRange(baseIndex, _positions.Count - baseIndex);
                _colours.RemoveRange(baseIndex, _colours.Count - baseIndex);
                return;
            }
            for (int i = 0; i < list.Count - 1; i++)
            {
                int a = baseIndex + i * 2;
                _indices.Add(a); _indices.Add(a + 1); _indices.Add(a + 2);
                _indices.Add(a + 1); _indices.Add(a + 3); _indices.Add(a + 2);
            }
            Shown += list.Count - 1;
            Brightest = Mathf.Max(Brightest, peak);
        }
    }
}
