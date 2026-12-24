using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// One body mesh's simulated cloth on the graphics card (Cloth/Resources/HacsCloth.compute): the garment's tables (<see cref="ClothGarment"/>), its points' state, and what the body's
    /// shader reads of it (<see cref="Out"/>: a point and a normal for each of the mesh's vertices, <see cref="Stat"/>: whether it broke). <see cref="Step"/> moves it on by a frame's
    /// seconds of the fight in a fixed number of steps; nothing is allocated a frame, and nothing is read back but four counts, a few frames late, for the log.
    /// </summary>
    public sealed class ClothPiece : IDisposable
    {
        /// <summary>The figures of the solver, the same for every man and place.</summary>
        public static class Spec
        {
            /// <summary>
            /// A step's length (s of the fight). The steps stand on the fight's own clock, at its multiples, whatever the frames drawn: the same moment has the same cloth
            /// played at any speed, and between two steps the cloth is drawn on along its speed. <see cref="MostTicks"/>: the most a frame (a longer frame's first are left out);
            /// <see cref="Settle"/>: the steps cloth laid anew is given before it is shown (<see cref="Settled"/>), <see cref="SettleEach"/> a frame beside the frame's own; <see cref="Passes"/>: passes over every colour a step.
            /// </summary>
            public static float Tick = 1f / 120f;
            public static int MostTicks = 6, Settle = 90, SettleEach = 6, SettlePasses = 2, Passes = 5;
            /// <summary><see cref="Drag"/>: how fast (1/s) cloth takes the air's speed along its face; <see cref="Face"/>: across its face, where the air catches it.</summary>
            public static float Gravity = 9.81f, Drag = 0.6f, Face = 6f, Damp = 0.35f;
            /// <summary>The pull (per mass, 1/s²) of a point to its own place on the body, the cut's shape: so much where the cloth is fitted, falling to <see cref="HoldLeast"/> where it hangs wholly free.</summary>
            public static float Hold = 600f, HoldLeast = 30f;
            /// <summary>How much longer than the cloth a tether is; how thick the cloth lies on the body (m); the body's push per mass (1/s²); how fast cloth on the body loses its slide (1/s).</summary>
            public static float Slack = 0.02f, Thick = 0.006f, Push = 4e5f, Friction = 14f;
            /// <summary>How fast (1/s) cloth on a limb takes the limb's speed: little, so it slides down a rising thigh (the ground's hold is <see cref="Friction"/>).</summary>
            public static float Slide = 1.5f;
            /// <summary>Further than this (m) from its place a point is broken; no point goes faster (m/s); a point's share of its step.</summary>
            public static float MostOff = 1.2f, MostSpeed = 25f, Relax = 1f;
            /// <summary>A gap in the fight's time longer than this (s), or a step back, lays the cloth anew.</summary>
            public static float Seek = 0.25f;
            /// <summary>How much of the air's speed (Kit/ClothWind.cs AIR_NOW, the falling snow's wind) the cloth feels: it hangs in a man's lee as much as in the open.</summary>
            public static float Wind = 0.5f;
        }

        public const int CapsMost = 16;

        private static readonly int BonesId = Shader.PropertyToID("_Bones"), RestId = Shader.PropertyToID("_Rest"), SkinBId = Shader.PropertyToID("_SkinB"), SkinWId = Shader.PropertyToID("_SkinW"),
            InfoId = Shader.PropertyToID("_Info"), RangeId = Shader.PropertyToID("_Range"), LinksId = Shader.PropertyToID("_Links"), FansId = Shader.PropertyToID("_Fans"), MapId = Shader.PropertyToID("_Map"),
            PosId = Shader.PropertyToID("_Pos"), PrevId = Shader.PropertyToID("_Prev"), VelId = Shader.PropertyToID("_Vel"), InertId = Shader.PropertyToID("_Inert"), SkinNowId = Shader.PropertyToID("_SkinNow"),
            SkinWasId = Shader.PropertyToID("_SkinWas"), NrmId = Shader.PropertyToID("_Nrm"), OutId = Shader.PropertyToID("_ClothOut"), StatId = Shader.PropertyToID("_Stat"),
            CountId = Shader.PropertyToID("_Count"), FromId = Shader.PropertyToID("_From"), VerticesId = Shader.PropertyToID("_Vertices"), RowBaseId = Shader.PropertyToID("_RowBase"), ResetId = Shader.PropertyToID("_Reset"),
            CapCountId = Shader.PropertyToID("_CapCount"), HId = Shader.PropertyToID("_H"), TId = Shader.PropertyToID("_T"), TimeId = Shader.PropertyToID("_Time"), AheadId = Shader.PropertyToID("_Ahead"), HoldId = Shader.PropertyToID("_Hold"), FaceId = Shader.PropertyToID("_Face"), SlideId = Shader.PropertyToID("_Slide"), HoldLeastId = Shader.PropertyToID("_HoldLeast"), StayId = Shader.PropertyToID("_Stay"), ReachId = Shader.PropertyToID("_Reach"), GroundId = Shader.PropertyToID("_Ground"),
            ThickId = Shader.PropertyToID("_Thick"), GravityId = Shader.PropertyToID("_Gravity"), DragId = Shader.PropertyToID("_Drag"), DampId = Shader.PropertyToID("_Damp"), SlackId = Shader.PropertyToID("_Slack"),
            PushId = Shader.PropertyToID("_Push"), FrictionId = Shader.PropertyToID("_Friction"), MostOffId = Shader.PropertyToID("_MostOff"), MostSpeedId = Shader.PropertyToID("_MostSpeed"),
            RelaxId = Shader.PropertyToID("_Relax"), FrameDtId = Shader.PropertyToID("_FrameDt"), WindId = Shader.PropertyToID("_Wind"),
            CapAId = Shader.PropertyToID("_CapA"), CapBId = Shader.PropertyToID("_CapB"), CapAWasId = Shader.PropertyToID("_CapAWas"), CapBWasId = Shader.PropertyToID("_CapBWas");

        public readonly ClothGarment Garment;
        public readonly int Vertices;
        /// <summary>What the body's shader reads.</summary>
        public ComputeBuffer Out { get; private set; }
        public ComputeBuffer Stat { get; private set; }
        /// <summary>The body's capsules this frame, each end's place and radius (Unity axes); the caller fills them before <see cref="Step"/>.</summary>
        public readonly Vector4[] CapA = new Vector4[CapsMost], CapB = new Vector4[CapsMost];
        public int Caps;
        /// <summary>The last counts read back: broken points, points in the body, points on it, points whole. And how often it broke and was laid anew.</summary>
        public int Broken, Inside, Touching, Whole, Breaks;
        /// <summary>Dispatches in the last step.</summary>
        public int Dispatches;
        /// <summary>The steps of the last frame.</summary>
        public int Ticks;

        private readonly ComputeShader _cs;
        private readonly int _skin, _predict, _solve, _finish, _check, _out;
        private readonly ComputeBuffer _rest, _skinB, _skinW, _info, _range, _links, _fans, _map, _pos, _prev, _vel, _inert, _skinNow, _skinWas, _nrm;
        private readonly Vector4[] _capAWas = new Vector4[CapsMost], _capBWas = new Vector4[CapsMost];
        private readonly uint[] _zeros = new uint[4];
        private readonly Action<AsyncGPUReadbackRequest> _read;
        private bool _reading, _fresh = true, _disposed;
        private int _capsWas, _quiet, _stepped, _settling;
        /// <summary>Laid anew, the cloth has had its steps of settling and may be shown.</summary>
        public bool Settled => !_fresh && _settling == 0;

        public ClothPiece(ComputeShader cs, ClothGarment garment, int vertices)
        {
            _cs = cs;
            Garment = garment;
            Vertices = vertices;
            _skin = cs.FindKernel("Skin"); _predict = cs.FindKernel("Predict"); _solve = cs.FindKernel("Solve"); _finish = cs.FindKernel("Finish"); _check = cs.FindKernel("Check"); _out = cs.FindKernel("Out");
            int n = garment.Count;
            _rest = Made(garment.Rest, n, 16); _skinB = Made(garment.Bones, n, 16); _skinW = Made(garment.Weights, n, 16); _info = Made(garment.Info, n, 16);
            _range = new ComputeBuffer(n, 16); _range.SetData(garment.Range);
            _links = Made(garment.Links, garment.Links.Length / 4, 16);
            _fans = new ComputeBuffer(Math.Max(1, garment.Fans.Length / 2), 8); if (garment.Fans.Length > 0) _fans.SetData(garment.Fans);
            _map = new ComputeBuffer(vertices, 4); _map.SetData(garment.Map);
            _pos = new ComputeBuffer(n, 16); _prev = new ComputeBuffer(n, 16); _vel = new ComputeBuffer(n, 16); _inert = new ComputeBuffer(n, 16);
            _skinNow = new ComputeBuffer(n, 16); _skinWas = new ComputeBuffer(n, 16); _nrm = new ComputeBuffer(n, 16);
            Out = new ComputeBuffer(vertices * 2, 16);
            Out.SetData(new Vector4[vertices * 2]);
            Stat = new ComputeBuffer(4, 4);
            // (till it has stepped once it says it is broken: the body's own cloth is drawn)
            Stat.SetData(new uint[] { 1, 0, 0, 0 });
            _read = Read;
        }

        private static ComputeBuffer Made(float[] data, int count, int stride)
        {
            var buffer = new ComputeBuffer(Math.Max(1, count), stride);
            if (count > 0) buffer.SetData(data);
            return buffer;
        }

        /// <summary>Lay the cloth anew on the man as he stands at the next step.</summary>
        public void Lay() => _fresh = true;

        /// <summary>
        /// A frame: the cloth moved on by <paramref name="dt"/> seconds of the fight (none: it holds as it is, on a body that may have moved), in steps of <see cref="Spec.Tick"/>.
        /// <paramref name="bones"/>: the bodies' bone rows; <paramref name="rowBase"/>: this mesh's first row in them. The capsules are <see cref="CapA"/>, <see cref="CapB"/>.
        /// </summary>
        public void Step(ComputeBuffer bones, int rowBase, double dt, double time, float ground, Vector4 wind)
        {
            if (_disposed) return;
            Dispatches = 0;
            if (dt > Spec.Seek || dt < 0) _fresh = true;
            // (the fight stands still, or was wound to another moment: the whole settling in this frame, a slow frame nobody sees; in play it is spread)
            bool atOnce = dt <= 0 || dt > Spec.Seek;
            dt = Math.Max(0, dt);
            double h = Math.Max(1e-4, Spec.Tick), was = time - dt;
            Ticks = 0;
            if (_fresh || Caps != _capsWas) { Array.Copy(CapA, _capAWas, CapsMost); Array.Copy(CapB, _capBWas, CapsMost); _capsWas = Caps; }
            ComputeShader cs = _cs;
            cs.SetInt(CountId, Garment.Count);
            cs.SetInt(VerticesId, Vertices);
            cs.SetInt(RowBaseId, rowBase);
            cs.SetInt(ResetId, _fresh ? 1 : 0);
            cs.SetInt(CapCountId, Caps);
            cs.SetFloat(GroundId, ground);
            cs.SetFloat(ThickId, Spec.Thick);
            cs.SetFloat(GravityId, Spec.Gravity);
            cs.SetFloat(HoldId, Spec.Hold);
            cs.SetFloat(FaceId, Spec.Face);
            cs.SetFloat(HoldLeastId, Spec.HoldLeast);
            cs.SetFloat(StayId, (float)ClothGarment.Spec.Stay);
            cs.SetFloat(ReachId, (float)ClothGarment.Spec.Reach);
            cs.SetFloat(DragId, Spec.Drag);
            cs.SetFloat(DampId, Spec.Damp);
            cs.SetFloat(SlackId, Spec.Slack);
            cs.SetFloat(PushId, Spec.Push);
            cs.SetFloat(FrictionId, Spec.Friction);
            cs.SetFloat(SlideId, Spec.Slide);
            cs.SetFloat(MostOffId, Spec.MostOff);
            cs.SetFloat(MostSpeedId, Spec.MostSpeed);
            cs.SetFloat(RelaxId, Spec.Relax);
            cs.SetFloat(FrameDtId, Mathf.Max((float)dt, 1e-5f));
            cs.SetVector(WindId, wind);
            cs.SetVectorArray(CapAId, CapA);
            cs.SetVectorArray(CapBId, CapB);
            cs.SetVectorArray(CapAWasId, _capAWas);
            cs.SetVectorArray(CapBWasId, _capBWas);
            int all = (Garment.Count + 63) / 64;

            Bind(_skin, bones);
            cs.Dispatch(_skin, all, 1, 1);
            Dispatches++;
            bool laid = _fresh;
            _fresh = false;
            if (laid) _quiet = 6;
            else if (_quiet > 0) _quiet--;
            // the steps that fall in this frame, each at its own moment of the fight
            // (laid anew: its settling beside the frames' own steps, so many a frame, on the body as the frame began; unseen until done, so no frame pays for all of it)
            if (laid) _settling = Math.Max(0, Spec.Settle);
            long last = (long)Math.Floor(time / h), first = (long)Math.Floor(was / h) + 1;
            if (last - first + 1 > Spec.MostTicks) first = last - Spec.MostTicks + 1;
            int more = atOnce ? _settling : Math.Min(_settling, Math.Max(1, Spec.SettleEach));
            _settling -= more;
            first -= more;
            if (last >= first)
            {
                int passes = Math.Max(1, Spec.Passes), settling = Math.Max(1, Math.Min(Spec.Passes, Spec.SettlePasses));
                long own = first + more;
                cs.SetFloat(HId, (float)h);
                Bind(_predict, bones);
                Bind(_solve, bones);
                Bind(_finish, bones);
                for (long tick = first; tick <= last; tick++)
                {
                    double t = tick * h;
                    cs.SetFloat(TId, dt <= 0 ? 1f : Mathf.Clamp01((float)((t - was) / dt)));
                    cs.SetFloat(TimeId, (float)(t % 1000.0));
                    cs.Dispatch(_predict, all, 1, 1);
                    Dispatches++;
                    // (a settling step wants the cloth at rest, not exact: fewer passes, so a cloth laid in a pause costs one short frame)
                    for (int pass = 0, most = tick < own ? settling : passes; pass < most; pass++)
                        for (int c = 0; c < Garment.ColourCount.Length; c++)
                        {
                            int some = Garment.ColourCount[c];
                            if (some == 0) continue;
                            cs.SetInt(FromId, Garment.ColourFrom[c]);
                            cs.SetInt(CountId, some);
                            cs.Dispatch(_solve, (some + 63) / 64, 1, 1);
                            Dispatches++;
                        }
                    cs.SetInt(CountId, Garment.Count);
                    cs.Dispatch(_finish, all, 1, 1);
                    Dispatches++;
                    Ticks++;
                }
            }
            // (drawn on from the last step to the frame's own moment along each point's speed)
            cs.SetFloat(AheadId, (float)Math.Max(0, Math.Min(h, time - last * h)));
            cs.SetFloat(TId, 1f);
            Stat.SetData(_zeros);
            Bind(_check, bones);
            cs.Dispatch(_check, all, 1, 1);
            Bind(_out, bones);
            cs.Dispatch(_out, (Vertices + 63) / 64, 1, 1);
            Dispatches += 2;
            Array.Copy(CapA, _capAWas, CapsMost);
            Array.Copy(CapB, _capBWas, CapsMost);
            // (the counts every fourth frame: the shader itself goes back to the body's own cloth in the frame a point breaks)
            if (!_reading && (_stepped++ & 3) == 0) { _reading = true; AsyncGPUReadback.Request(Stat, _read); }
        }

        private void Bind(int kernel, ComputeBuffer bones)
        {
            ComputeShader cs = _cs;
            cs.SetBuffer(kernel, BonesId, bones);
            cs.SetBuffer(kernel, RestId, _rest); cs.SetBuffer(kernel, SkinBId, _skinB); cs.SetBuffer(kernel, SkinWId, _skinW); cs.SetBuffer(kernel, InfoId, _info);
            cs.SetBuffer(kernel, RangeId, _range); cs.SetBuffer(kernel, LinksId, _links); cs.SetBuffer(kernel, FansId, _fans); cs.SetBuffer(kernel, MapId, _map);
            cs.SetBuffer(kernel, PosId, _pos); cs.SetBuffer(kernel, PrevId, _prev); cs.SetBuffer(kernel, VelId, _vel); cs.SetBuffer(kernel, InertId, _inert);
            cs.SetBuffer(kernel, SkinNowId, _skinNow); cs.SetBuffer(kernel, SkinWasId, _skinWas); cs.SetBuffer(kernel, NrmId, _nrm);
            cs.SetBuffer(kernel, OutId, Out); cs.SetBuffer(kernel, StatId, Stat);
        }

        private void Read(AsyncGPUReadbackRequest request)
        {
            _reading = false;
            if (_disposed || request.hasError) return;
            NativeArray<uint> counts = request.GetData<uint>();
            if (counts.Length < 4) return;
            Broken = (int)counts[0]; Inside = (int)counts[1]; Touching = (int)counts[2]; Whole = (int)counts[3];
            // (broken: the shader has drawn the body's own cloth since the frame it broke; laid anew here)
            if (Broken > 0 && !_fresh && _quiet == 0) { Breaks++; _fresh = true; }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (ComputeBuffer buffer in new[] { _rest, _skinB, _skinW, _info, _range, _links, _fans, _map, _pos, _prev, _vel, _inert, _skinNow, _skinWas, _nrm, Out, Stat }) buffer?.Release();
        }
    }
}
