using System;
using System.Collections.Generic;
using UnityEngine;
using Hacs.Sim;
using Hacs.Viewer.Showcase.Blood;

namespace Hacs.Viewer
{
    /// <summary>
    /// A man cut apart: a limb or his head off (the fight's loose piece carries it), or his trunk cut through (two limp bodies). No mesh is cut. Each bone's frame is where that bone really is,
    /// on him or on the piece, so what is fixed to a bone (a hand, a shoe, a head, a helmet) goes with it by itself; and what is skinned (his body, his armour, his kit) is drawn once more for
    /// each part, the bones of the other parts drawn in to the place of the cut, where the skin closes to a point under the cut's raw face (<see cref="Cuts"/>).
    /// </summary>
    public sealed partial class BodyRenderer
    {
        /// <summary>One part of a man that is off him: which of his bones are in it, where it was cut, and how it lay when it was first drawn.</summary>
        private sealed class CutPart
        {
            public WoundRecord.Piece Piece;
            public int Shown, Root;
            /// <summary>The hand alone, off at the wrist (0 left, 1 right, -1 none): no bone of the rig's, but a mesh of its own at the forearm's end (HandsFeetRenderer).</summary>
            public int Hand = -1;
            public BoneFrame HandFrame;
            public BoneFrame[] Lay;
            public D3[] LayPoints;
            public D3 LayJoint, OnHim, OnPart;
            public double[] LayTurn;
            public bool Drawn;
        }

        /// <summary>The raw face of a cut: where it is, the way out of the flesh, and its radius (m), in Unity's axes.</summary>
        public readonly struct CutFace
        {
            public readonly Vector3 At, Out;
            public readonly float Radius;
            public CutFace(Vector3 at, Vector3 way, float radius) { At = at; Out = way; Radius = radius; }
        }

        private const int Uppers = 1 << Rig.Chest | 1 << Rig.Neck | 1 << Rig.Head | 1 << Rig.LClavicle | 1 << Rig.LUpperArm | 1 << Rig.LForearm | 1 << Rig.RClavicle | 1 << Rig.RUpperArm | 1 << Rig.RForearm;
        private const int LeftArm = 1 << Rig.LClavicle | 1 << Rig.LUpperArm | 1 << Rig.LForearm, RightArm = 1 << Rig.RClavicle | 1 << Rig.RUpperArm | 1 << Rig.RForearm;

        private readonly Dictionary<int, List<CutPart>> _cutMen = new Dictionary<int, List<CutPart>>();
        private readonly List<float[]> _cutRows = new List<float[]>();
        private readonly List<ComputeBuffer> _cutBones = new List<ComputeBuffer>();
        private readonly List<int> _cutClose = new List<int>();
        private readonly List<CutFace> _cuts = new List<CutFace>();
        private readonly D3[] _cutPoints = new D3[P.Count];
        private readonly BoneFrame[] _cutFrames = new BoneFrame[Rig.BoneCount];
        private bool[] _cutCulled = Array.Empty<bool>();
        private WoundRecord _cutFrom;
        private int _cutPieces, _cutEvents;
        private bool _drawingParts;

        /// <summary>The raw faces of the cuts of the men drawn this frame.</summary>
        public IReadOnlyList<CutFace> Cuts => _cuts;

        /// <summary>The parts <paramref name="i"/> has lost, as drawn (0: he is whole).</summary>
        public int PartsOff(int i) => _cutMen.TryGetValue(i, out List<CutPart> parts) ? parts.Count : 0;

        /// <summary>Whether <paramref name="i"/> has a hand off at the wrist: his kit's hands, all of one piece with its sleeves, are then not drawn, and his own, or his fists, are.</summary>
        private bool HandCut(int i)
        {
            if (_cutMen.Count > 0 && _cutMen.TryGetValue(i, out List<CutPart> parts)) foreach (CutPart part in parts) if (part.Hand >= 0 && part.Drawn) return true;
            return false;
        }

        private readonly Dictionary<int, SkinParts> _skinParts = new Dictionary<int, SkinParts>();

        /// <summary>What lies on his skin is told which part of him each bone is in (null: he is whole).</summary>
        private SkinParts PartsOf(int i)
        {
            if (_cutMen.Count == 0 || !_cutMen.TryGetValue(i, out List<CutPart> parts)) return null;
            if (!_skinParts.TryGetValue(i, out SkinParts of)) _skinParts[i] = of = new SkinParts();
            Array.Clear(of.Of, 0, of.Of.Length);
            of.HandOff[0] = of.HandOff[1] = false;
            for (int p = 0; p < parts.Count; p++)
            {
                CutPart part = parts[p];
                if (!part.Drawn) continue;
                if (part.Hand >= 0) { of.HandOff[part.Hand] = true; of.Hands[part.Hand] = part.HandFrame; }
                for (int bone = 0; bone < Rig.BoneCount; bone++) if ((part.Shown >> bone & 1) != 0) of.Of[bone] = p + 1;
            }
            return of;
        }

        private static int BonesOff(string joint, string side)
        {
            bool l = side == "l";
            int upper = 1 << (l ? Rig.LUpperArm : Rig.RUpperArm), fore = 1 << (l ? Rig.LForearm : Rig.RForearm), thigh = 1 << (l ? Rig.LThigh : Rig.RThigh), shin = 1 << (l ? Rig.LShin : Rig.RShin), foot = 1 << (l ? Rig.LFoot : Rig.RFoot);
            switch (joint)
            {
                case "shoulder": return upper | fore;
                case "elbow": return fore;
                case "hip": return thigh | shin | foot;
                case "knee": return shin | foot;
                case "ankle": return foot;
                case "neck": return 1 << Rig.Head;
                default: return 0;
            }
        }

        private static int RootOf(int shown)
        {
            for (int bone = 0; bone < Rig.BoneCount; bone++) if ((shown >> bone & 1) != 0) return bone;
            return 0;
        }

        /// <summary>What has been cut off whom since the last frame, from the fight's record.</summary>
        private void CutsRead(IFrameSource source)
        {
            _cuts.Clear();
            WoundRecord record = source is LiveJsFrames live ? live.Wounds : null;
            if (!ReferenceEquals(record, _cutFrom)) { _cutFrom = record; _cutPieces = _cutEvents = 0; _cutMen.Clear(); _skinParts.Clear(); }
            if (record?.Pieces == null || record.Events == null) return;
            for (; _cutPieces < record.Pieces.Length; _cutPieces++)
            {
                WoundRecord.Piece piece = record.Pieces[_cutPieces];
                int shown = BonesOff(piece.Joint, piece.Side);
                if (piece.Joint == "wrist") CutOff(piece.Owner, new CutPart { Piece = piece, Hand = piece.Side == "l" ? 0 : 1, Root = piece.Side == "l" ? Rig.LForearm : Rig.RForearm });
                else if (shown != 0) CutOff(piece.Owner, new CutPart { Piece = piece, Shown = shown, Root = RootOf(shown) });
            }
            for (; _cutEvents < record.Events.Length; _cutEvents++)
            {
                WoundRecord.Wound wound = record.Events[_cutEvents];
                if (wound.Kind == "severed" && (wound.Flags & WoundRecord.FlagTrunk) != 0) CutOff(wound.A, new CutPart { Shown = Uppers, Root = Rig.Chest });
            }
        }

        private void CutOff(int i, CutPart part)
        {
            if (i < 0 || i >= _men.Length || _men[i] == null || _men[i].Machine != MachineKind.None) return;
            if (!_cutMen.TryGetValue(i, out List<CutPart> parts)) _cutMen[i] = parts = new List<CutPart>();
            // (cut again further up the same limb: the piece already off is not on this one)
            foreach (CutPart before in parts) if (before.Piece != null) part.Shown &= ~before.Shown;
            if (part.Shown != 0 || part.Hand >= 0) parts.Add(part);
            _men[i].Stale = true;
        }

        /// <summary>The bones of a man cut apart, right after they are made of his particles: each part's where it lies.</summary>
        private void CutBones(Man man, FrameBuffer frame, int i)
        {
            if (frame == _warm || !_cutMen.TryGetValue(i, out List<CutPart> parts)) return;
            foreach (CutPart part in parts)
            {
                if (part.Piece == null) { part.OnHim = man.Frames[Rig.Spine].End; part.OnPart = man.Frames[Rig.Chest].Origin; part.Drawn = true; continue; }
                WoundRecord.Piece piece = part.Piece;
                part.Drawn = piece.Count > 0;
                if (!part.Drawn) continue;
                double now = DrawnAt(frame) / _frameSeconds;
                if (!(Math.Abs(now - frame.Frame) < 1.5)) now = frame.Frame;
                double at = Math.Max(0, Math.Min(piece.Count - 1, now - piece.First));
                int k = (int)at * 7, next = Math.Min(piece.Count - 1, (int)at + 1) * 7;
                double share = at - Math.Floor(at), s = 0, size = 0;
                var turn = new double[4];
                for (int c = 0; c < 4; c++) s += piece.At[k + 3 + c] * piece.At[next + 3 + c];
                for (int c = 0; c < 4; c++) { turn[c] = piece.At[k + 3 + c] * (1 - share) + (s < 0 ? -1 : 1) * piece.At[next + 3 + c] * share; size += turn[c] * turn[c]; }
                for (int c = 0; c < 4; c++) turn[c] /= Math.Sqrt(Math.Max(size, 1e-12));
                D3 centre = new D3(piece.At[k] + (piece.At[next] - piece.At[k]) * share, piece.At[k + 1] + (piece.At[next + 1] - piece.At[k + 1]) * share, piece.At[k + 2] + (piece.At[next + 2] - piece.At[k + 2]) * share);
                D3 joint = D3.Add(centre, Turned(turn, new D3(piece.Cut[0], piece.Cut[1], piece.Cut[2])));
                part.OnHim = part.Hand >= 0 ? man.Frames[part.Root].End : part.Root == Rig.Head ? man.Frames[Rig.Neck].Origin : man.Frames[part.Root].Origin;
                if (part.Lay == null)
                {
                    part.Lay = (BoneFrame[])man.Frames.Clone();
                    part.LayPoints = (D3[])_points.Clone();
                    part.LayJoint = part.OnHim;
                    part.LayTurn = turn;
                }
                double[] by = Times(turn, new[] { -part.LayTurn[0], -part.LayTurn[1], -part.LayTurn[2], part.LayTurn[3] });
                D3 Moved(in D3 p) => D3.Add(joint, Turned(by, D3.Sub(p, part.LayJoint)));
                if (part.Hand >= 0)
                {
                    BoneFrame arm = part.Lay[part.Root];
                    part.HandFrame = new BoneFrame { Origin = Moved(arm.Origin), End = Moved(arm.End), X = Turned(by, arm.X), Y = Turned(by, arm.Y), Z = Turned(by, arm.Z) };
                    PosedPoint(i, EndOf(part.Root), Moved(part.LayPoints[EndOf(part.Root)]));
                }
                for (int bone = 0; bone < Rig.BoneCount; bone++)
                {
                    if ((part.Shown >> bone & 1) == 0) continue;
                    BoneFrame lay = part.Lay[bone];
                    man.Frames[bone] = new BoneFrame { Origin = Moved(lay.Origin), End = Moved(lay.End), X = Turned(by, lay.X), Y = Turned(by, lay.Y), Z = Turned(by, lay.Z) };
                    int point = EndOf(bone);
                    if (point >= 0) PosedPoint(i, point, Moved(part.LayPoints[point]));
                }
                part.OnPart = joint;
            }
        }

        /// <summary>The way a man's hand lies (0 left, 1 right): his forearm's, or, cut off at the wrist, its own.</summary>
        public BoneFrame HandFrameOf(int i, int hand, BoneFrame[] frames)
        {
            if (_cutMen.TryGetValue(i, out List<CutPart> parts)) foreach (CutPart part in parts) if (part.Hand == hand && part.Drawn) return part.HandFrame;
            return frames[hand == 0 ? Rig.LForearm : Rig.RForearm];
        }

        private static int EndOf(int bone)
        {
            switch (bone)
            {
                case Rig.Head: return P.Head;
                case Rig.LUpperArm: return P.LElbow;
                case Rig.RUpperArm: return P.RElbow;
                case Rig.LForearm: return P.LHand;
                case Rig.RForearm: return P.RHand;
                case Rig.LThigh: return P.LKnee;
                case Rig.RThigh: return P.RKnee;
                case Rig.LShin: return P.LFoot;
                case Rig.RShin: return P.RFoot;
                default: return -1;
            }
        }

        private void PosedPoint(int i, int point, in D3 at)
        {
            int to = i * FrameBuffer.ParticleFloats + point * 3;
            _posed.Particles[to] = (float)at.X;
            _posed.Particles[to + 1] = (float)at.Y;
            _posed.Particles[to + 2] = (float)SimDrawn.Z(at.Z);
        }

        private static D3 Turned(double[] q, in D3 v)
        {
            var u = new D3(q[0], q[1], q[2]);
            D3 t = D3.Scale(D3.Cross(u, v), 2);
            return D3.Add(D3.Add(v, D3.Scale(t, q[3])), D3.Cross(u, t));
        }

        private static double[] Times(double[] a, double[] b) => new[]
        {
            a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1], a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0],
            a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3], a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2],
        };

        /// <summary>
        /// The bones of a man cut through the trunk: his particles are two limp bodies', so each half is given the rest of a skeleton along its own trunk (the lower's from its hips and thighs,
        /// the upper's from its shoulders and head), and each bone is taken from its half's. True where he is such a man.
        /// </summary>
        private bool TrunkBones(Man man, FrameBuffer frame, int i)
        {
            if (frame == _warm || !_cutMen.TryGetValue(i, out List<CutPart> parts)) return false;
            CutPart cut = null;
            foreach (CutPart part in parts) if (part.Piece == null) cut = part;
            if (cut == null) return false;
            cut.LayPoints ??= Rig.BindPoints(man.CutBody);
            D3[] bind = cut.LayPoints;
            double trunk = bind[P.Neck].Y - bind[P.Pelvis].Y;
            // (an arm whose shoulder was under a slanting cut went with the legs)
            double span = D3.Length(D3.Sub(bind[P.LShoulder], bind[P.Neck])) * 1.5;
            bool left = D3.Length(D3.Sub(_points[P.LShoulder], _points[P.Neck])) < span, right = D3.Length(D3.Sub(_points[P.RShoulder], _points[P.Neck])) < span;
            cut.Shown = Uppers & ~(left ? 0 : LeftArm) & ~(right ? 0 : RightArm);
            Array.Copy(_points, _cutPoints, P.Count);
            // The lower half's.
            D3 pelvis = _points[P.Pelvis], side = D3.Normalize(D3.Sub(_points[P.LHip], _points[P.RHip]));
            D3 up = Square(D3.Sub(pelvis, D3.Scale(D3.Add(_points[P.LKnee], _points[P.RKnee]), 0.5)), side);
            D3 neck = D3.Add(pelvis, D3.Scale(up, trunk));
            _cutPoints[P.Neck] = neck;
            _cutPoints[P.Head] = D3.Add(neck, D3.Scale(up, D3.Length(D3.Sub(bind[P.Head], bind[P.Neck]))));
            if (left) Hang(P.LShoulder, P.LElbow, P.LHand, bind, P.Neck, neck, side, up, 1);
            if (right) Hang(P.RShoulder, P.RElbow, P.RHand, bind, P.Neck, neck, side, up, -1);
            man.Rig.BoneFrames(_cutPoints, _cutFrames, null);
            // The upper half's, in the shared points: whatever reads them after reads this man's.
            neck = _points[P.Neck];
            side = left && right ? D3.Normalize(D3.Sub(_points[P.LShoulder], _points[P.RShoulder])) : left ? D3.Normalize(D3.Sub(_points[P.LShoulder], neck)) : right ? D3.Normalize(D3.Sub(neck, _points[P.RShoulder])) : side;
            up = Square(D3.Sub(_points[P.Head], neck), side);
            pelvis = D3.Add(neck, D3.Scale(up, -trunk));
            Array.Copy(_points, _cutPoints, P.Count);
            _cutPoints[P.Pelvis] = pelvis;
            Hang(P.LHip, P.LKnee, P.LFoot, bind, P.Pelvis, pelvis, side, up, 1);
            Hang(P.RHip, P.RKnee, P.RFoot, bind, P.Pelvis, pelvis, side, up, -1);
            if (!left) Hang(P.LShoulder, P.LElbow, P.LHand, bind, P.Neck, neck, side, up, 1);
            if (!right) Hang(P.RShoulder, P.RElbow, P.RHand, bind, P.Neck, neck, side, up, -1);
            man.Rig.BoneFrames(_cutPoints, man.Frames, null);
            for (int bone = 0; bone < Rig.BoneCount; bone++) if ((cut.Shown >> bone & 1) == 0) man.Frames[bone] = _cutFrames[bone];
            return true;
        }

        private static D3 Square(in D3 way, in D3 side)
        {
            D3 up = D3.Sub(way, D3.Scale(side, D3.Dot(way, side)));
            return D3.Length(up) > 1e-6 ? D3.Normalize(up) : D3.Normalize(D3.Cross(side, Math.Abs(side.Y) < 0.9 ? D3.UnitY : D3.UnitX));
        }

        // A limb the half has not got, hung straight down from where its trunk would have it.
        private void Hang(int root, int middle, int end, D3[] bind, int from, in D3 at, in D3 side, in D3 up, double sign)
        {
            D3 off = D3.Sub(bind[root], bind[from]);
            D3 joint = D3.Add(at, D3.Add(D3.Scale(up, off.Y), D3.Scale(side, sign * Math.Abs(off.Z))));
            _cutPoints[root] = joint;
            _cutPoints[middle] = D3.Add(joint, D3.Scale(up, -D3.Length(D3.Sub(bind[middle], bind[root]))));
            _cutPoints[end] = D3.Add(_cutPoints[middle], D3.Scale(up, -D3.Length(D3.Sub(bind[end], bind[middle]))));
        }

        /// <summary>The blocks of a man cut apart, once they are written: a copy for each part with the rest of him drawn in to its cut, and his own with the parts drawn in to theirs.</summary>
        private void CutBlocks(Man man, int i)
        {
            if (!_cutMen.TryGetValue(i, out List<CutPart> parts)) return;
            for (int p = 0; p < parts.Count; p++)
            {
                if (_cutRows.Count <= p) { _cutRows.Add(new float[_boneRows.Length]); _cutBones.Add(null); }
                CutPart part = parts[p];
                if (!part.Drawn || part.Shown == 0) continue;
                float[] rows = _cutRows[p];
                foreach ((int block, int count, KitModel model) in BlocksOf(man))
                {
                    int head = model == null ? 0 : KitHeader;
                    Array.Copy(_boneRows, block * 12, rows, block * 12, (head + count) * 12);
                    for (int bone = 0; bone < count; bone++) if ((part.Shown >> RigBoneOf(bone, model) & 1) == 0) DrawIn(rows, block + head + bone, part.OnPart);
                }
            }
            foreach (CutPart part in parts)
            {
                if (!part.Drawn) continue;
                foreach ((int block, int count, KitModel model) in BlocksOf(man))
                {
                    int head = model == null ? 0 : KitHeader;
                    for (int bone = 0; bone < count; bone++) if ((part.Shown >> RigBoneOf(bone, model) & 1) != 0) DrawIn(_boneRows, block + head + bone, part.OnHim);
                }
            }
        }

        private IEnumerable<(int Block, int Count, KitModel Model)> BlocksOf(Man man)
        {
            yield return (man.Block, LoftSkirts.On ? SwayBones : Rig.BoneCount, null);
            if (man.Kit == null) yield break;
            KitModel model = man.Kit.Set.Levels[man.Kit.Level];
            yield return (man.Kit.At, model.Bones.Count, model);
            if (man.Kit.Fade < 0) yield break;
            model = man.Kit.Set.Levels[man.Kit.Leaving];
            yield return (_fadeAt[man.Kit.Fade], model.Bones.Count, model);
        }

        // The rig's bone a skin's or a kit's bone hangs from, itself for one of the rig's (a skirt's hang from the hips).
        private static int RigBoneOf(int bone, KitModel model)
        {
            while (bone >= Rig.BoneCount && model != null) bone = model.Bones.Bones[bone - Rig.BoneCount].Parent;
            return bone >= Rig.BoneCount || bone < 0 ? Rig.Pelvis : bone;
        }

        // (Not quite to nothing: a normal keeps its way.)
        private static void DrawIn(float[] rows, int bone, in D3 to)
        {
            int at = bone * 12;
            for (int r = 0; r < 3; r++)
            {
                rows[at + r * 4] *= 1e-3f; rows[at + r * 4 + 1] *= 1e-3f; rows[at + r * 4 + 2] *= 1e-3f;
                rows[at + r * 4 + 3] = r == 0 ? (float)to.X : r == 1 ? (float)to.Y : (float)SimDrawn.Z(to.Z);
            }
        }

        /// <summary>The parts drawn: every skin's and kit's calls again, for the men with a part, by the part's bones; and the cuts' faces noted.</summary>
        private void DrawParted(Vector3 eye)
        {
            if (_cutMen.Count == 0) return;
            int most = 0;
            foreach (KeyValuePair<int, List<CutPart>> man in _cutMen)
            {
                if (_culled[man.Key]) continue;
                foreach (CutPart part in man.Value) if (part.Drawn) Faces(_men[man.Key], part);
                most = Math.Max(most, man.Value.Count);
            }
            if (_bones == null || most == 0) return;
            if (_cutCulled.Length != _culled.Length) _cutCulled = new bool[_culled.Length];
            bool[] culled = _culled;
            float[] rows = _boneRows;
            ComputeBuffer bones = _bones;
            _cutClose.Clear();
            _cutClose.AddRange(_closeDrawn);
            _drawingParts = true;
            for (int p = 0; p < most && p < _cutRows.Count; p++)
            {
                for (int i = 0; i < culled.Length; i++) _cutCulled[i] = true;
                foreach (KeyValuePair<int, List<CutPart>> man in _cutMen) if (man.Value.Count > p && man.Value[p].Drawn && man.Value[p].Shown != 0) _cutCulled[man.Key] = culled[man.Key];
                _closeDrawn.Clear();
                foreach (int i in _cutClose) if (!_cutCulled[i]) _closeDrawn.Add(i);
                _cutBones[p] ??= new ComputeBuffer(rows.Length / 4, 16);
                _cutBones[p].SetData(_cutRows[p]);
                _culled = _cutCulled;
                _boneRows = _cutRows[p];
                _bones = _cutBones[p];
                _block.SetBuffer(BonesId, _bones);
                DrawSkins();
                DrawClose();
                DrawKits(eye);
            }
            _drawingParts = false;
            _culled = culled;
            _boneRows = rows;
            _bones = bones;
            _block.SetBuffer(BonesId, _bones);
            _closeDrawn.Clear();
            _closeDrawn.AddRange(_cutClose);
        }

        // A cut's two faces, his and the part's, across the limb there.
        private void Faces(Man man, CutPart part)
        {
            BoneFrame root = man.Frames[part.Root];
            D3 way = part.Piece == null ? man.Frames[Rig.Spine].Y : part.Root == Rig.Head ? man.Frames[Rig.Neck].Y : D3.Normalize(D3.Sub(part.Lay[part.Root].End, part.Lay[part.Root].Origin));
            float radius = part.Piece == null ? 0.075f * (float)man.HeightM : part.Root == Rig.Head ? 0.034f * (float)man.HeightM : 0.85f * (float)part.Piece.Radius;
            _cuts.Add(new CutFace(Drawn(part.OnHim), Drawn(part.Hand >= 0 ? man.Frames[part.Root].Y : way), radius));
            if (part.Hand >= 0) return;
            D3 back = D3.Scale(part.Piece == null ? root.Y : D3.Normalize(D3.Sub(root.End, root.Origin)), -1);
            _cuts.Add(new CutFace(Drawn(part.OnPart), Drawn(back), radius));
        }

        private static Vector3 Drawn(in D3 v) => new Vector3((float)v.X, (float)v.Y, (float)SimDrawn.Z(v.Z));

        private void CutsRelease()
        {
            foreach (ComputeBuffer buffer in _cutBones) buffer?.Release();
            _cutBones.Clear();
            _cutRows.Clear();
            _cutMen.Clear();
            _skinParts.Clear();
            _cutFrom = null;
        }
    }
}
