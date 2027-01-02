using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>A man's skin as he is drawn this moment: its mesh at rest, his bones' inverses for it and the bone frames he was last posed with (<see cref="BodyRenderer.SkinOf"/>).</summary>
    public readonly struct SkinPose
    {
        public readonly LoftMesh Mesh;
        public readonly double[] Inverses;
        public readonly BoneFrame[] Frames;
        /// <summary>The parts he is cut into; null: he is whole.</summary>
        public readonly SkinParts Parts;

        public SkinPose(LoftMesh mesh, double[] inverses, BoneFrame[] frames, SkinParts parts = null)
        {
            Parts = parts;
            Mesh = mesh;
            Inverses = inverses;
            Frames = frames;
        }
    }

    /// <summary>A man cut apart: the part each of his bones is in (0: still him), and where a hand off at the wrist lies, as its forearm's frame (it has no bone of its own).</summary>
    public sealed class SkinParts
    {
        public readonly int[] Of = new int[Rig.BoneCount];
        public readonly bool[] HandOff = new bool[2];
        public readonly BoneFrame[] Hands = new BoneFrame[2];
    }

    /// <summary>
    /// A place fixed on a man's skin (a wound, a blot of blood): kept on the skin at rest, with the bones and weights of the vertex it lies by, and posed by the sum that
    /// poses the skin (<see cref="Skinning"/>). So it lies where its skin is drawn at every speed and every share of a frame, and bends with a joint as the skin does.
    /// </summary>
    public struct SkinAnchor
    {
        /// <summary>A thing further than this from any skin of its bone (m) lies on no skin (a head's, a hand's: other meshes, stiff on their bone): it keeps to the bone.</summary>
        public const double Reach = 0.1;

        /// <summary>The place, a way along the skin and the way out of it, on the skin at rest.</summary>
        public D3 At, Line, Out;
        private int _b0, _b1, _b2, _b3;
        private double _w0, _w1, _w2, _w3;
        private LoftMesh _mesh;
        // (the bone it was laid on: where he is cut apart it goes with that bone's part, whatever else its skin hung from)
        private int _bone;
        private bool _onHand;

        public bool Lies(LoftMesh mesh) => _mesh != null && ReferenceEquals(mesh, _mesh);
        public void Clear() => _mesh = null;

        /// <summary>Laid on the skin of <paramref name="on"/> from a place, a line and a way out in the axes of <paramref name="bone"/> (a zero line or way out: it has none).</summary>
        public static SkinAnchor Lay(in SkinPose on, int bone, in D3 place, in D3 line, in D3 @out)
        {
            LoftMesh mesh = on.Mesh;
            var rest = new double[Skinning.Floats];
            Skinning.Invert(on.Inverses, bone * Skinning.Floats, rest, 0);
            D3 p = D3.Add(Turn(rest, 0, place), new D3(rest[12], rest[13], rest[14]));
            var anchor = new SkinAnchor { _mesh = mesh, At = p, Line = Unit(Turn(rest, 0, line)), Out = Unit(Turn(rest, 0, @out)), _b0 = bone, _w0 = 1, _bone = bone, _onHand = OnHand(on.Frames[bone], bone, place) };
            int nearest = -1;
            double least = Reach * Reach;
            for (int v = 0; v < mesh.Vertices; v++)
            {
                int s = v * 4;
                if (!(mesh.SkinIndex[s] == bone && mesh.SkinWeight[s] > 0 || mesh.SkinIndex[s + 1] == bone && mesh.SkinWeight[s + 1] > 0
                    || mesh.SkinIndex[s + 2] == bone && mesh.SkinWeight[s + 2] > 0 || mesh.SkinIndex[s + 3] == bone && mesh.SkinWeight[s + 3] > 0)) continue;
                D3 off = D3.Sub(Read(mesh.Positions, v), p);
                double far = D3.Dot(off, off);
                if (far >= least || D3.Dot(Read(mesh.Normals, v), anchor.Out) < 0) continue;
                least = far;
                nearest = v;
            }
            if (nearest < 0) return anchor;
            // (let down onto the skin along its own way out: a blow is met by the simulation's plain shapes, which the drawn skin does not fill or passes)
            D3 normal = Unit(Read(mesh.Normals, nearest));
            anchor.At = D3.Add(p, D3.Scale(normal, D3.Dot(D3.Sub(Read(mesh.Positions, nearest), p), normal)));
            if (D3.Dot(anchor.Out, anchor.Out) > 0) anchor.Out = normal;
            anchor.Line = Unit(D3.Sub(anchor.Line, D3.Scale(normal, D3.Dot(anchor.Line, normal))));
            int from = nearest * 4;
            double all = (double)mesh.SkinWeight[from] + mesh.SkinWeight[from + 1] + mesh.SkinWeight[from + 2] + mesh.SkinWeight[from + 3];
            anchor._b0 = mesh.SkinIndex[from]; anchor._b1 = mesh.SkinIndex[from + 1]; anchor._b2 = mesh.SkinIndex[from + 2]; anchor._b3 = mesh.SkinIndex[from + 3];
            anchor._w0 = mesh.SkinWeight[from] / all; anchor._w1 = mesh.SkinWeight[from + 1] / all; anchor._w2 = mesh.SkinWeight[from + 2] / all; anchor._w3 = mesh.SkinWeight[from + 3] / all;
            return anchor;
        }

        /// <summary>Where it is on the skin as drawn, in the world (the simulation's axes).</summary>
        public void Pose(in SkinPose on, out D3 at, out D3 line, out D3 @out)
        {
            at = line = @out = default;
            SkinParts parts = on.Parts;
            if (parts != null)
            {
                int hand = _bone == Rig.LForearm ? 0 : 1;
                if (_onHand && parts.HandOff[hand])
                {
                    Ride(on, _bone, parts.Hands[hand], 1, ref at, ref line, ref @out);
                    return;
                }
                int part = parts.Of[_bone];
                double w0 = parts.Of[_b0] == part ? _w0 : 0, w1 = parts.Of[_b1] == part ? _w1 : 0, w2 = parts.Of[_b2] == part ? _w2 : 0, w3 = parts.Of[_b3] == part ? _w3 : 0, all = w0 + w1 + w2 + w3;
                if (all > 0)
                {
                    Weigh(on, _b0, w0 / all, ref at, ref line, ref @out);
                    Weigh(on, _b1, w1 / all, ref at, ref line, ref @out);
                    Weigh(on, _b2, w2 / all, ref at, ref line, ref @out);
                    Weigh(on, _b3, w3 / all, ref at, ref line, ref @out);
                }
                else Weigh(on, _bone, 1, ref at, ref line, ref @out);
                line = Unit(line);
                @out = Unit(@out);
                return;
            }
            Weigh(on, _b0, _w0, ref at, ref line, ref @out);
            Weigh(on, _b1, _w1, ref at, ref line, ref @out);
            Weigh(on, _b2, _w2, ref at, ref line, ref @out);
            Weigh(on, _b3, _w3, ref at, ref line, ref @out);
            line = Unit(line);
            @out = Unit(@out);
        }

        private void Weigh(in SkinPose on, int bone, double weight, ref D3 at, ref D3 line, ref D3 @out)
        {
            if (weight > 0) Ride(on, bone, on.Frames[bone], weight, ref at, ref line, ref @out);
        }

        private void Ride(in SkinPose on, int bone, in BoneFrame frame, double weight, ref D3 at, ref D3 line, ref D3 @out)
        {
            int m = bone * Skinning.Floats;
            double[] inverse = on.Inverses;
            D3 local = D3.Add(Turn(inverse, m, At), new D3(inverse[m + 12], inverse[m + 13], inverse[m + 14]));
            at = D3.Add(at, D3.Scale(D3.Add(frame.Origin, Out3(frame, local)), weight));
            line = D3.Add(line, D3.Scale(Out3(frame, Turn(inverse, m, Line)), weight));
            @out = D3.Add(@out, D3.Scale(Out3(frame, Turn(inverse, m, Out)), weight));
        }

        /// <summary>Whether a place in a forearm's axes is past the wrist: on the hand.</summary>
        private static bool OnHand(in BoneFrame arm, int bone, in D3 place)
        {
            if (bone != Rig.LForearm && bone != Rig.RForearm) return false;
            D3 along = D3.Sub(arm.End, arm.Origin);
            return D3.Dot(Out3(arm, place), along) > 0.85 * D3.Dot(along, along);
        }

        private static D3 Out3(in BoneFrame f, in D3 v) => D3.Add(D3.Add(D3.Scale(f.X, v.X), D3.Scale(f.Y, v.Y)), D3.Scale(f.Z, v.Z));
        private static D3 Turn(double[] m, int at, in D3 v) =>
            new D3(m[at] * v.X + m[at + 4] * v.Y + m[at + 8] * v.Z, m[at + 1] * v.X + m[at + 5] * v.Y + m[at + 9] * v.Z, m[at + 2] * v.X + m[at + 6] * v.Y + m[at + 10] * v.Z);
        private static D3 Read(float[] from, int v) => new D3(from[v * 3], from[v * 3 + 1], from[v * 3 + 2]);
        private static D3 Unit(in D3 v)
        {
            double length = D3.Length(v);
            return length > 1e-9 ? D3.Scale(v, 1 / length) : default;
        }
    }
}
