using System;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase.Blood
{
    /// <summary>
    /// The page's blood and marks run on a recorded fight, frame after frame as main.js runs them at a steady 60 fps (the frame's events
    /// first, consumeEvents :2402: woundBlood, markOfBlow, markSpatter, the bladeBlock's wound, severView's blood; then updateBlood with
    /// 1/60): the same order and the same scatter as unity/Tools~/golden/blood.mjs, which is its golden. A man's velocity (the replay lacks
    /// fighter.v) is his particles' move over the last frame. Run forward one frame at a time; a seek back starts again from frame 0 (the
    /// scatter is a seeded stream: the same frame always looks the same). JS axes throughout.
    /// </summary>
    public sealed class BloodPlayer
    {
        public const double Dt = 1.0 / 60;

        public readonly IFrameSource Source;
        public readonly WoundRecord Wounds;
        public readonly BloodSim Blood;
        public readonly BloodMarks[] Marks;
        public readonly BloodWorld World;
        public readonly uint Seed;
        /// <summary>Each man's bone frames now (rig.js boneFrames then coherentFrames, from frame 0, as the viewer poses him), JS axes.</summary>
        public readonly BoneFrame[][] Frames;
        /// <summary>The last frame run (-1: none yet).</summary>
        public int Frame { get; private set; } = -1;

        private readonly Rig[] _rigs;
        private readonly BoneFrame[][] _previous;
        private readonly bool[] _hasFrames;
        private readonly FrameBuffer _buffer;
        private double[][] _pieceDebris;
        private int[] _pieceOf;

        public BloodPlayer(IFrameSource source, WoundRecord wounds, uint seed)
        {
            Source = source;
            Wounds = wounds;
            Seed = seed;
            int men = source.FighterCount;
            if (wounds.BloodMl.Length != men) throw new ArgumentException($"wounds file has {wounds.BloodMl.Length} men, the replay {men}");
            Blood = new BloodSim(new BloodRandom(seed));
            World = new BloodWorld(men, wounds.BloodMl);
            Marks = new BloodMarks[men];
            Frames = new BoneFrame[men][];
            _previous = new BoneFrame[men][];
            _hasFrames = new bool[men];
            _rigs = new Rig[men];
            for (int i = 0; i < men; i++)
            {
                Marks[i] = new BloodMarks();
                Frames[i] = new BoneFrame[Rig.BoneCount];
                _previous[i] = new BoneFrame[Rig.BoneCount];
                BodyRecord body = source.Fighter(i).Body;
                if (body != null) _rigs[i] = new Rig(body);
            }
            _buffer = source.CreateBuffer();
            _pieceDebris = Array.Empty<double[]>();
            KnowPieces();
        }

        /// <summary>Each piece's debris row and its index by id; again when the record has more pieces (slice LS2: a live record grows).</summary>
        private void KnowPieces()
        {
            WoundRecord wounds = Wounds;
            if (_pieceDebris.Length == wounds.Pieces.Length && _pieceOf != null) return;
            var debris = new double[wounds.Pieces.Length][];
            for (int i = 0; i < debris.Length; i++) debris[i] = i < _pieceDebris.Length ? _pieceDebris[i] : new double[7];
            _pieceDebris = debris;
            int most = 0;
            foreach (var piece in wounds.Pieces) most = Math.Max(most, piece.Id + 1);
            _pieceOf = new int[Math.Max(most, 1)];
            Array.Fill(_pieceOf, -1);
            for (int i = 0; i < wounds.Pieces.Length; i++) _pieceOf[wounds.Pieces[i].Id] = i;
        }

        /// <summary>Back to before frame 0.</summary>
        public void Reset()
        {
            Settle();
            Blood.Clear();
            Blood.Random.Reset(Seed);
            foreach (BloodMarks marks in Marks) marks.Clear();
            Array.Clear(_hasFrames, 0, _hasFrames.Length);
            Frame = -1;
        }

        /// <summary>
        /// Run to <paramref name="frame"/> (clamped to the record): forward a frame at a time; back, again from the start. (round 26) At most
        /// <paramref name="most"/> frames forward in one call (0: all): a live battle's frames come two at a time, and a draw that ran both at once
        /// was a slow one; the next draw runs the rest. The same frames run in the same order: only when.
        /// </summary>
        public void RunTo(int frame, int most = 0)
        {
            frame = Math.Min(frame, Math.Min(Source.FrameCount, Wounds.Frames) - 1);
            if (frame < Frame) Reset();
            int ran = 0;
            // (round 30: a frame being made ahead is the next one: finished first, or dropped when not wanted)
            if (_aheadFrame >= 0)
            {
                if (_aheadFrame <= frame && (most <= 0 || ran < most)) { FinishAhead(); ran++; }
                else Settle();
            }
            while (Frame < frame && (most <= 0 || ran < most)) { Step(); ran++; }
        }

        /// <summary>The clock of the frame run (s).</summary>
        public double Time => Frame * Dt;

        private void Step()
        {
            int frame = Frame + 1;
            KnowPieces();
            Source.ReadFrame(frame, _buffer);
            _stepFrame = frame;
            // (round 26: each man's move and bone frames are his own: on the viewer's workers, a few men to a batch, when there are many; the same
            // numbers, as each man's are made by the same calls)
            if (World.Count >= ParallelFrom && ViewerWorkers.BloodThreads > 1 && !ViewerWorkers.AsBefore)
                System.Threading.Tasks.Parallel.For(0, (World.Count + Batch - 1) / Batch, ViewerWorkers.InFrame, _manBatch ??= ManBatch);
            else
                for (int id = 0; id < World.Count; id++) Man(id);
            Rest(frame);
        }

        /// <summary>The step's part after the men's moves: the debris, the frame's events, the blood's own step (main thread: the ground is read from a texture).</summary>
        private void Rest(int frame)
        {
            for (int i = 0; i < Wounds.Pieces.Length; i++)
            {
                WoundRecord.Piece piece = Wounds.Pieces[i];
                int k = frame - piece.First;
                if (k < 0) continue;
                Array.Copy(piece.At, Math.Min(k, piece.Count - 1) * 7, _pieceDebris[i], 0, 7);
            }
            foreach (WoundRecord.Wound e in Wounds.Events)
            {
                if (e.Frame != frame) continue;
                bool weapon = e.Has(WoundRecord.FlagWeapon);
                if (weapon && (e.Kind == "landed" || e.Kind == "blocked")) Blood.Wound(e);
                if (e.Kind == "landed" && e.Point != null && !string.IsNullOrEmpty(e.Target))
                {
                    double time = frame * Dt;
                    Marks[e.B].OfBlow(FramesOf(e.B), e, time);
                    double cut = WoundRecord.Wound.Or0(e.Cut);
                    if (weapon && cut + WoundRecord.Wound.Or0(e.Pierce) > 4 && e.Has(WoundRecord.FlagBleeds) && cut > 20)
                        Marks[e.A].OfSpatter(FramesOf(e.A), e, time, Blood.Random);
                }
                if (e.Kind == "bladeBlock" && WoundRecord.Wound.Or0(e.Cut) > 1) Blood.Wound(e);
                if (e.Kind == "severed") Sever(e, frame);
            }
            Blood.Step(World, Dt);
            Frame = frame;
        }

        private const int ParallelFrom = 64, Batch = 32;
        private int _stepFrame;
        private Action<int> _manBatch;
        [ThreadStatic] private static D3[] _pointsHere;

        private void ManBatch(int batch)
        {
            int end = Math.Min(World.Count, (batch + 1) * Batch);
            for (int id = batch * Batch; id < end; id++) Man(id);
        }

        /// <summary>One man's move over the frame and his bone frames now (<see cref="Step"/>'s part for him).</summary>
        private void Man(int id)
        {
            int frame = _stepFrame;
            double[] x = World.X[id];
            Move(frame, _buffer.Particles, id, x, x, World.V[id]);
            World.BloodLost[id] = Wounds.LostAt(id, frame);
            if (_rigs[id] == null) return;
            BoneFrame[] now3 = _previous[id];
            Bones(id, x, now3);
            _previous[id] = Frames[id];
            Frames[id] = now3;
            _hasFrames[id] = true;
        }

        /// <summary>A man's particles at <paramref name="frame"/> into <paramref name="into"/> and his velocity since <paramref name="from"/> (they may be one array).</summary>
        private static void Move(int frame, float[] particles, int id, double[] from, double[] into, double[] v)
        {
            int at = id * FrameBuffer.ParticleFloats;
            for (int k = 0; k < 45; k++)
            {
                // (JS axes: the reader's z back, exact)
                double now = k % 3 == 2 ? SimDrawn.Z(particles[at + k]) : particles[at + k];
                v[k] = frame == 0 ? 0 : (now - from[k]) / Dt;
                into[k] = now;
            }
        }

        /// <summary>A man's bone frames for the particles <paramref name="x"/>, turned from his frames now, into <paramref name="into"/>.</summary>
        private void Bones(int id, double[] x, BoneFrame[] into)
        {
            D3[] points = _pointsHere ??= new D3[P.Count];
            for (int p = 0; p < P.Count; p++) points[p] = new D3(x[p * 3], x[p * 3 + 1], x[p * 3 + 2]);
            _rigs[id].BoneFrames(points, into);
            Rig.CoherentFrames(into, _hasFrames[id] ? Frames[id] : null);
        }

        // ---- (round 30) a live battle's next frame's men, made ahead on the viewer's workers

        private FrameBuffer _aheadBuffer;
        private double[][] _aheadX, _aheadV;
        private int _aheadFrame = -1, _aheadNext;
        private System.Threading.WaitCallback _aheadWork;

        // (round 32, the rare long blood frame: a worker below normal priority on a busy machine was put aside by the system while it held a batch of
        // 32 men, and the main thread waited on it, once 324 ms.) Each man is now taken alone and made into the maker's own arrays; he is put in by
        // whoever finishes him first (a man's state goes free, being made, being put in, in: <see cref="_aheadState"/>, the frame's generation times
        // four plus that). The main thread, when it must have the frame, makes every man not yet in itself, the one a stalled worker holds among
        // them: it never waits on a worker but for the few copies of a man being put in. A late worker's man is dropped (its state is of a frame done).
        private int[] _aheadState;
        private int _aheadGen;
        private const int Free = 0, Making = 1, Putting = 2, In = 3;
        [ThreadStatic] private static double[] _ownX, _ownV;
        [ThreadStatic] private static BoneFrame[] _ownFrames;

        /// <summary>(round 32, tests) Milliseconds a worker sleeps after taking a man: a worker the system has put aside.</summary>
        public static int StallForTest;

        /// <summary>
        /// (round 30, the live frame's tail) A live battle's run: the frame whose men were made ahead (on the viewer's workers, since the last draw)
        /// finished here (the debris, the events, the blood's step: the main thread's light part), and the next frame's men started ahead. One frame a
        /// draw, as <see cref="RunTo"/> with one; the blood is shown a draw later than the men (the same frames, in the same order, the same numbers:
        /// each man's are made by the same calls, into arrays of their own until the frame is finished).
        /// </summary>
        public void RunLive(int frame)
        {
            frame = Math.Min(frame, Math.Min(Source.FrameCount, Wounds.Frames) - 1);
            if (frame < Frame) Reset();
            if (_aheadFrame >= 0)
            {
                if (_aheadFrame <= frame) FinishAhead();
                else Settle();
            }
            if (Frame < frame) StartAhead();
        }

        /// <summary>Whether a frame's men are being made ahead.</summary>
        public bool Ahead => _aheadFrame >= 0;

        /// <summary>Drop the men being made ahead (a seek, a reset, the player let go): none not yet put in is put in after this.</summary>
        public void Settle()
        {
            if (_aheadFrame < 0) return;
            int g = _aheadGen * 4;
            for (int id = 0; id < _aheadState.Length; id++)
            {
                var spin = new System.Threading.SpinWait();
                while (true)
                {
                    int s = System.Threading.Volatile.Read(ref _aheadState[id]);
                    if (s == g + In) break;
                    if (s == g + Putting) { spin.SpinOnce(); continue; }
                    if (System.Threading.Interlocked.CompareExchange(ref _aheadState[id], g + In, s) == s) break;
                }
            }
            _aheadFrame = -1;
        }

        private void StartAhead()
        {
            int men = World.Count;
            if (_aheadBuffer == null)
            {
                _aheadBuffer = Source.CreateBuffer();
                _aheadX = new double[men][];
                _aheadV = new double[men][];
                for (int i = 0; i < men; i++) { _aheadX[i] = new double[45]; _aheadV[i] = new double[45]; }
                _aheadState = new int[men];
                for (int i = 0; i < men; i++) _aheadState[i] = In;
            }
            int frame = Frame + 1;
            Source.ReadFrame(frame, _aheadBuffer);
            _aheadFrame = frame;
            // (the men's states of the new generation, then the generation, then the counter: a worker takes a man only by his state's being free in its generation)
            int gen = (_aheadGen + 1) & 0x0FFFFFFF;
            for (int id = 0; id < men; id++) System.Threading.Volatile.Write(ref _aheadState[id], gen * 4 + Free);
            System.Threading.Volatile.Write(ref _aheadGen, gen);
            System.Threading.Interlocked.Exchange(ref _aheadNext, 0);
            if (men == 0) return;
            int workers = Math.Min(ViewerWorkers.BloodAheadWorkers, men);
            for (int w = 0; w < workers; w++) ViewerWorkers.Queue(_aheadWork ??= _ => TakeMen(true), null);
        }

        /// <summary>Free men taken one by one until none is left (a worker's, and the main thread's first when it must have the frame).</summary>
        private void TakeMen(bool worker)
        {
            int gen = System.Threading.Volatile.Read(ref _aheadGen), g = gen * 4, frame = _aheadFrame;
            while (true)
            {
                int id = System.Threading.Interlocked.Increment(ref _aheadNext) - 1;
                if (id >= _aheadState.Length || System.Threading.Volatile.Read(ref _aheadGen) != gen) return;
                if (System.Threading.Interlocked.CompareExchange(ref _aheadState[id], g + Making, g + Free) != g + Free) continue;
                if (worker && StallForTest > 0) System.Threading.Thread.Sleep(StallForTest);
                MakeOwn(id, frame);
                if (System.Threading.Interlocked.CompareExchange(ref _aheadState[id], g + Putting, g + Making) != g + Making) continue;
                PutOwn(id);
                System.Threading.Volatile.Write(ref _aheadState[id], g + In);
            }
        }

        /// <summary>A man's part of the frame made ahead, into the maker's own arrays (nothing another thread reads is written).</summary>
        private void MakeOwn(int id, int frame)
        {
            double[] x = _ownX ??= new double[45], v = _ownV ??= new double[45];
            Move(frame, _aheadBuffer.Particles, id, World.X[id], x, v);
            if (_rigs[id] != null) Bones(id, x, _ownFrames ??= new BoneFrame[Rig.BoneCount]);
        }

        /// <summary>The maker's man put in: into the ahead arrays and his spare bone frames.</summary>
        private void PutOwn(int id)
        {
            Array.Copy(_ownX, _aheadX[id], 45);
            Array.Copy(_ownV, _aheadV[id], 45);
            if (_rigs[id] != null) Array.Copy(_ownFrames, _previous[id], Rig.BoneCount);
        }

        /// <summary>The frame made ahead taken in (its men's arrays swapped in) and finished.</summary>
        private void FinishAhead()
        {
            TakeMen(false);
            // (the men a worker still holds: made here too, and put in by whichever is first)
            int g = _aheadGen * 4, frame = _aheadFrame;
            for (int id = 0; id < _aheadState.Length; id++)
            {
                bool made = false;
                var spin = new System.Threading.SpinWait();
                while (true)
                {
                    int s = System.Threading.Volatile.Read(ref _aheadState[id]);
                    if (s == g + In) break;
                    if (s == g + Putting) { spin.SpinOnce(); continue; }
                    if (!made) { MakeOwn(id, frame); made = true; continue; }
                    if (System.Threading.Interlocked.CompareExchange(ref _aheadState[id], g + Putting, s) != s) continue;
                    PutOwn(id);
                    System.Threading.Volatile.Write(ref _aheadState[id], g + In);
                    break;
                }
            }
            _aheadFrame = -1;
            KnowPieces();
            for (int id = 0; id < World.Count; id++)
            {
                (World.X[id], _aheadX[id]) = (_aheadX[id], World.X[id]);
                (World.V[id], _aheadV[id]) = (_aheadV[id], World.V[id]);
                World.BloodLost[id] = Wounds.LostAt(id, frame);
                if (_rigs[id] == null) continue;
                BoneFrame[] now3 = _previous[id];
                _previous[id] = Frames[id];
                Frames[id] = now3;
                _hasFrames[id] = true;
            }
            _stepFrame = frame;
            Rest(frame);
        }

        private BoneFrame[] FramesOf(int id) => id >= 0 && id < Frames.Length && _hasFrames[id] ? Frames[id] : null;

        /// <summary>severView's blood (weaponview.js :2746-2772), as the golden transcribes it: the stump's site and mark, the piece's emitter, the drops at the cut.</summary>
        private void Sever(WoundRecord.Wound e, int frame)
        {
            int id = e.A;
            string side = e.Side;
            int baseParticle, from, stays, goes = -1;
            bool left = side == "l";
            switch (e.Joint)
            {
                case "shoulder": baseParticle = left ? P.LShoulder : P.RShoulder; from = baseParticle; stays = Rig.Chest; goes = left ? Rig.LUpperArm : Rig.RUpperArm; break;
                case "elbow": baseParticle = left ? P.LElbow : P.RElbow; from = left ? P.LShoulder : P.RShoulder; stays = left ? Rig.LUpperArm : Rig.RUpperArm; goes = left ? Rig.LForearm : Rig.RForearm; break;
                case "wrist": baseParticle = left ? P.LHand : P.RHand; from = left ? P.LElbow : P.RElbow; stays = left ? Rig.LForearm : Rig.RForearm; break;
                case "hip": baseParticle = left ? P.LHip : P.RHip; from = baseParticle; stays = Rig.Pelvis; goes = left ? Rig.LThigh : Rig.RThigh; break;
                case "knee": baseParticle = left ? P.LKnee : P.RKnee; from = left ? P.LHip : P.RHip; stays = left ? Rig.LThigh : Rig.RThigh; goes = left ? Rig.LShin : Rig.RShin; break;
                case "ankle": baseParticle = left ? P.LFoot : P.RFoot; from = left ? P.LKnee : P.RKnee; stays = left ? Rig.LShin : Rig.RShin; goes = left ? Rig.LFoot : Rig.RFoot; break;
                case "neck": baseParticle = P.Head; from = P.Neck; stays = Rig.Chest; goes = Rig.Head; break;
                default: if (e.Has(WoundRecord.FlagTrunk)) SeverTrunk(e, frame); return;
            }
            int piece = e.Debris < _pieceOf.Length ? _pieceOf[e.Debris] : -1;
            if (piece < 0 || frame < Wounds.Pieces[piece].First) return;
            Blood.SetSite(id, baseParticle, from);
            BoneFrame[] frames = FramesOf(id);
            double reach = Math.Min(0.07, Wounds.Pieces[piece].Radius * 0.7 + 0.015);
            if (frames != null)
            {
                Marks[id].Add(stays, frames[stays], e.Point[0], e.Point[1], e.Point[2], null, null, BloodMarks.Wound, 0, 0, reach, 0, 0, (frame - 1) * Dt);
                // (and the part's own cut end, by the bones as they were before it: his are no longer the part's)
                if (goes >= 0) Marks[id].Add(goes, _previous[id][goes], e.Point[0], e.Point[1], e.Point[2], null, null, BloodMarks.Wound, 0, 0, reach, 0, 0, (frame - 1) * Dt);
            }
            bool head = e.Joint == "neck";
            Blood.AddPieceEmitter(Wounds.Pieces[piece], _pieceDebris[piece], head ? BloodSim.HeadSeconds : BloodSim.PieceSeconds, head ? 1.6 : 1);
            Blood.Spawn(e.Point[0], e.Point[1], e.Point[2], 0, 1, 0, 40, 3.2);
            // (a neck's burst and jet: not transcribed, no fight here has one; the golden throws if one comes)
        }

        /// <summary>The trunk cut through: both halves bloody at the cut, a burst out of each, and his blood from there run out of the lower, up off the legs.</summary>
        private void SeverTrunk(WoundRecord.Wound e, int frame)
        {
            int id = e.A;
            Blood.SetSite(id, P.Pelvis, P.LKnee);
            BoneFrame[] frames = FramesOf(id);
            if (frames != null)
                foreach (int bone in new[] { Rig.Spine, Rig.Chest })
                    Marks[id].Add(bone, _previous[id][bone], e.Point[0], e.Point[1], e.Point[2], null, null, BloodMarks.Wound, 0, 0, 0.11, 0, 0, (frame - 1) * Dt);
            double[] n = e.Normal ?? new double[] { 0, 1, 0 };
            Blood.Spawn(e.Point[0], e.Point[1], e.Point[2], n[0], n[1], n[2], 60, 2.4);
            Blood.Spawn(e.Point[0], e.Point[1], e.Point[2], -n[0], -n[1], -n[2], 60, 2.4);
        }
    }
}
