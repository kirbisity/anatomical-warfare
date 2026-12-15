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
            float[] particles = _buffer.Particles;
            double[] x = World.X[id], v = World.V[id];
            int at = id * FrameBuffer.ParticleFloats;
            for (int k = 0; k < 45; k++)
            {
                // (JS axes: the reader's z negated back, exact)
                double now = k % 3 == 2 ? -particles[at + k] : particles[at + k];
                v[k] = frame == 0 ? 0 : (now - x[k]) / Dt;
                x[k] = now;
            }
            World.BloodLost[id] = Wounds.LostAt(id, frame);
            if (_rigs[id] == null) return;
            D3[] points = _pointsHere ??= new D3[P.Count];
            for (int p = 0; p < P.Count; p++) points[p] = new D3(x[p * 3], x[p * 3 + 1], x[p * 3 + 2]);
            BoneFrame[] now3 = _previous[id];
            _rigs[id].BoneFrames(points, now3);
            Rig.CoherentFrames(now3, _hasFrames[id] ? Frames[id] : null);
            _previous[id] = Frames[id];
            Frames[id] = now3;
            _hasFrames[id] = true;
        }

        private BoneFrame[] FramesOf(int id) => id >= 0 && id < Frames.Length && _hasFrames[id] ? Frames[id] : null;

        /// <summary>severView's blood (weaponview.js :2746-2772), as the golden transcribes it: the stump's site and mark, the piece's emitter, the drops at the cut.</summary>
        private void Sever(WoundRecord.Wound e, int frame)
        {
            int id = e.A;
            string side = e.Side;
            int baseParticle, from, stays;
            bool left = side == "l";
            switch (e.Joint)
            {
                case "shoulder": baseParticle = left ? P.LShoulder : P.RShoulder; from = baseParticle; stays = Rig.Chest; break;
                case "elbow": baseParticle = left ? P.LElbow : P.RElbow; from = left ? P.LShoulder : P.RShoulder; stays = left ? Rig.LUpperArm : Rig.RUpperArm; break;
                case "wrist": baseParticle = left ? P.LHand : P.RHand; from = left ? P.LElbow : P.RElbow; stays = left ? Rig.LForearm : Rig.RForearm; break;
                case "hip": baseParticle = left ? P.LHip : P.RHip; from = baseParticle; stays = Rig.Pelvis; break;
                case "knee": baseParticle = left ? P.LKnee : P.RKnee; from = left ? P.LHip : P.RHip; stays = left ? Rig.LThigh : Rig.RThigh; break;
                case "ankle": baseParticle = left ? P.LFoot : P.RFoot; from = left ? P.LKnee : P.RKnee; stays = left ? Rig.LShin : Rig.RShin; break;
                case "neck": baseParticle = P.Head; from = P.Neck; stays = Rig.Chest; break;
                default: return; // the trunk cut through (waist, chest): its halves are not in the record
            }
            int piece = e.Debris < _pieceOf.Length ? _pieceOf[e.Debris] : -1;
            if (piece < 0 || frame < Wounds.Pieces[piece].First) return;
            Blood.SetSite(id, baseParticle, from);
            BoneFrame[] frames = FramesOf(id);
            if (frames != null)
                Marks[id].Add(stays, frames[stays], e.Point[0], e.Point[1], e.Point[2], null, null, BloodMarks.Wound, 0, 0, Math.Min(0.07, Wounds.Pieces[piece].Radius * 0.7 + 0.015), 0, 0, (frame - 1) * Dt);
            bool head = e.Joint == "neck";
            Blood.AddPieceEmitter(Wounds.Pieces[piece], _pieceDebris[piece], head ? BloodSim.HeadSeconds : BloodSim.PieceSeconds, head ? 1.6 : 1);
            Blood.Spawn(e.Point[0], e.Point[1], e.Point[2], 0, 1, 0, 40, 3.2);
            // (a neck's burst and jet: not transcribed, no fight here has one; the golden throws if one comes)
        }
    }
}
