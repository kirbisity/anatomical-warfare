using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Showcase.Blood
{
    /// <summary>
    /// The marks harm leaves on a body (src/markview.js, ported line for line): a man's store of at most eight, each kept on the bone of the
    /// part it struck in that bone's own frame (MARK_STRIDE floats: bone, place, line, way out, kind, half, width, reach, strength, born,
    /// flags, rank), and laid from there on his skin (<see cref="SkinAnchor"/>) when it is first drawn; <see cref="Pose"/> puts them where that skin is drawn now, as marksPose fills the uniforms
    /// (A: where and half its length; B: its line and kind; C: width, reach, strength, how dry or how far come up; D: the way out and flags).
    /// JS axes. markDamage (harm with no blow) is not here: the record has no per-part damage.
    /// </summary>
    public sealed class BloodMarks
    {
        public const int Most = 8, Stride = 18;
        public const double SoakSeconds = 9, DryFrom = 25, DryTo = 110, BruiseSeconds = 14, Depth = 0.075, Run = 3.5, RunMost = 0.16;
        public const double Graze = 8, Deep = 45, Splits = 45;
        public const int Wound = 1, Blunt = 2, Score = 3, Spatter = 4, Burn = 5;
        public const int FlagSkin = 1, FlagBone = 2, FlagRuns = 4;

        public int Count;
        public readonly float[] Data = new float[Most * Stride];
        /// <summary>The posed marks: <see cref="Pose"/>'s uMarkA..D and count.</summary>
        public readonly float[] A = new float[Most * 4], B = new float[Most * 4], C = new float[Most * 4], D = new float[Most * 4];
        public int Posed;
        private readonly byte[] _order = new byte[Most];
        private readonly SkinAnchor[] _on = new SkinAnchor[Most];

        public void Clear() { Count = 0; Posed = 0; }

        private static double Rank(int kind, double half, double reach, int flags) =>
            (half + reach) * (kind == Wound ? ((flags & FlagRuns) != 0 ? 3.5 : 2.5) : kind == Spatter ? 0.4 : 1);

        /// <summary>markAdd: a mark on bone <paramref name="bone"/> (frame <paramref name="frame"/> now) at <paramref name="point"/>; null line: round; null out: all round.</summary>
        public void Add(int bone, in BoneFrame frame, double px, double py, double pz, double[] line, double[] @out, int kind, double half, double width, double reach, double strength, int flags, double time)
        {
            float[] data = Data;
            int slot = Count;
            if (slot >= Most)
            {
                double least = double.PositiveInfinity;
                for (int index = 0; index < Most; index++)
                {
                    double rank = data[index * Stride + 17];
                    if (rank < least)
                    {
                        least = rank;
                        slot = index;
                    }
                }
                if (Rank(kind, half, reach, flags) < least) return;
            }
            else Count++;
            _on[slot].Clear();
            int at = slot * Stride;
            double ox = px - frame.Origin.X, oy = py - frame.Origin.Y, oz = pz - frame.Origin.Z;
            data[at] = bone;
            data[at + 1] = (float)(ox * frame.X.X + oy * frame.X.Y + oz * frame.X.Z);
            data[at + 2] = (float)(ox * frame.Y.X + oy * frame.Y.Y + oz * frame.Y.Z);
            data[at + 3] = (float)(ox * frame.Z.X + oy * frame.Z.Y + oz * frame.Z.Z);
            double ax = 0, ay = 0, az = 0;
            if (line != null)
            {
                double into = @out != null ? line[0] * @out[0] + line[1] * @out[1] + line[2] * @out[2] : 0;
                double fx = line[0], fy = line[1], fz = line[2];
                if (@out != null) { fx = line[0] - @out[0] * into; fy = line[1] - @out[1] * into; fz = line[2] - @out[2] * into; }
                double length = JsMath.Hypot(fx, fy, fz);
                if (length > 1e-4)
                {
                    fx /= length; fy /= length; fz /= length;
                    ax = fx * frame.X.X + fy * frame.X.Y + fz * frame.X.Z;
                    ay = fx * frame.Y.X + fy * frame.Y.Y + fz * frame.Y.Z;
                    az = fx * frame.Z.X + fy * frame.Z.Y + fz * frame.Z.Z;
                }
                else half = 0;
            }
            data[at + 4] = (float)ax; data[at + 5] = (float)ay; data[at + 6] = (float)az;
            if (@out != null)
            {
                data[at + 7] = (float)(@out[0] * frame.X.X + @out[1] * frame.X.Y + @out[2] * frame.X.Z);
                data[at + 8] = (float)(@out[0] * frame.Y.X + @out[1] * frame.Y.Y + @out[2] * frame.Y.Z);
                data[at + 9] = (float)(@out[0] * frame.Z.X + @out[1] * frame.Z.Y + @out[2] * frame.Z.Z);
            }
            else data[at + 7] = data[at + 8] = data[at + 9] = 0;
            data[at + 10] = kind;
            data[at + 11] = (float)half;
            data[at + 12] = (float)width;
            data[at + 13] = (float)reach;
            data[at + 14] = (float)strength;
            data[at + 15] = (float)time;
            data[at + 16] = flags;
            data[at + 17] = (float)Rank(kind, half, reach, flags);
        }

        // markview.js MARK_BONE (rig.js BONE)
        private static int BoneOf(string target)
        {
            switch (target)
            {
                case "head": return Rig.Head;
                case "lUpperArm": return Rig.LUpperArm;
                case "rUpperArm": return Rig.RUpperArm;
                case "lForearm": return Rig.LForearm;
                case "rForearm": return Rig.RForearm;
                case "lThigh": return Rig.LThigh;
                case "rThigh": return Rig.RThigh;
                case "lShank": return Rig.LShin;
                case "rShank": return Rig.RShin;
                default: return Rig.Chest;
            }
        }

        /// <summary>markBone: the bone of the part a blow landed on, the trunk's by how high up it.</summary>
        private static int MarkBone(string target, BoneFrame[] frames, double[] point)
        {
            if (target != "trunk") return BoneOf(target);
            int best = Rig.Pelvis;
            foreach (int bone in TrunkBones)
            {
                BoneFrame f = frames[bone];
                if ((point[0] - f.Origin.X) * f.Y.X + (point[1] - f.Origin.Y) * f.Y.Y + (point[2] - f.Origin.Z) * f.Y.Z > 0) best = bone;
            }
            return best;
        }

        private static readonly int[] TrunkBones = { Rig.Spine, Rig.Chest };
        private static readonly int[] SpatterBones = { Rig.Chest, Rig.Head, Rig.LForearm, Rig.RForearm, Rig.LThigh, Rig.RThigh };
        private readonly double[] _across = new double[3], _spatterOut = new double[3];

        /// <summary>markOfBlow: the mark a landed blow leaves, from what it did. <paramref name="frames"/>: the struck man's bones now.</summary>
        public bool OfBlow(BoneFrame[] frames, WoundRecord.Wound e, double time)
        {
            if (frames == null || e.Point == null || string.IsNullOrEmpty(e.Target)) return false;
            int bone = MarkBone(e.Target, frames, e.Point);
            BoneFrame frame = frames[bone];
            double[] @out = e.Normal;
            double cut = WoundRecord.Wound.Or0(e.Cut), pierce = WoundRecord.Wound.Or0(e.Pierce);
            bool bleeds = e.Has(WoundRecord.FlagBleeds);
            if (cut > 1 || pierce > 1)
            {
                bool slash = cut >= pierce && e.Edge != null;
                bool graze = slash && cut < Graze;
                bool toBone = e.Has(WoundRecord.FlagBone) || e.Has(WoundRecord.FlagDeepCut) && cut > Deep * 1.6;
                bool deep = slash && (cut >= Deep || toBone);
                int flags = (bleeds ? FlagRuns : 0) + (toBone && slash ? FlagBone : 0);
                double width = graze ? 0.0013 : slash ? Math.Min(deep ? 0.013 : 0.007, 0.0025 + 0.00007 * cut) : Math.Min(0.009, 0.004 + 0.00008 * pierce);
                double reach = graze ? 0.004 : (bleeds ? 0.018 : 0.007) + Math.Min(0.045, 0.0004 * (cut + pierce));
                Add(bone, frame, e.Point[0], e.Point[1], e.Point[2], slash ? e.Edge : null, @out, Wound, slash ? BloodSim.GashHalf(cut) : 0, width, reach, graze ? 0.5 : 1, flags, time);
                return true;
            }
            double energy = WoundRecord.Wound.Or0(e.Energy);
            double edgeShare = WoundRecord.Wound.Or0(e.EdgeShare);
            if (e.Has(WoundRecord.FlagWeapon) && !e.Has(WoundRecord.FlagHaft) && edgeShare > 0.3 && energy > 3 && e.Edge != null)
            {
                Add(bone, frame, e.Point[0], e.Point[1], e.Point[2], e.Edge, @out, Score, Math.Min(0.09, 0.02 + 0.0006 * energy), 0.0022, 0, Math.Min(1, 0.4 + energy / 80), 0, time);
                return true;
            }
            double harm = double.IsNaN(e.Harm) ? 1 : e.Harm;
            double blunt = energy > 0 ? energy * harm : WoundRecord.Wound.Or0(e.Impulse) * WoundRecord.Wound.Or0(e.Speed) * 0.5;
            if (blunt < 6) return false;
            Add(bone, frame, e.Point[0], e.Point[1], e.Point[2], null, @out, Blunt, 0, 0, Math.Min(0.07, 0.02 + 0.0006 * blunt), Math.Min(1, 0.3 + blunt / 90), 0, time);
            if (blunt >= Splits && @out != null)
            {
                if (Math.Abs(@out[1]) < 0.9) { _across[0] = @out[2]; _across[1] = 0; _across[2] = -@out[0]; }
                else { _across[0] = 1; _across[1] = 0; _across[2] = 0; }
                Add(bone, frame, e.Point[0], e.Point[1], e.Point[2], _across, @out, Wound, Math.Min(0.03, 0.008 + 0.00015 * blunt), 0.0022, 0.012, 1, FlagSkin + (blunt > Splits * 1.5 ? FlagRuns : 0), time);
            }
            return true;
        }

        /// <summary>markSpatter: blood thrown on the man who made a cut, on the part of him nearest the wound within 1.3 m.</summary>
        public bool OfSpatter(BoneFrame[] frames, WoundRecord.Wound e, double time, BloodRandom random, double within = 1.3)
        {
            if (frames == null || e.Point == null) return false;
            int best = -1;
            double nearest = within;
            foreach (int bone in SpatterBones)
            {
                D3 origin = frames[bone].Origin;
                double apart = JsMath.Hypot(origin.X - e.Point[0], origin.Y - e.Point[1], origin.Z - e.Point[2]);
                if (apart < nearest)
                {
                    nearest = apart;
                    best = bone;
                }
            }
            if (best < 0) return false;
            BoneFrame frame = frames[best];
            double mx = (frame.Origin.X + frame.End.X) / 2, my = (frame.Origin.Y + frame.End.Y) / 2, mz = (frame.Origin.Z + frame.End.Z) / 2;
            double tx = e.Point[0] - mx, ty = e.Point[1] - my, tz = e.Point[2] - mz;
            double length = JsMath.Hypot(tx, ty, tz);
            if (length == 0 || double.IsNaN(length)) length = 1;
            double[] @out = _spatterOut;
            @out[0] = tx / length; @out[1] = ty / length; @out[2] = tz / length;
            double reach = 0.07 + 0.05 * random.Next();
            Add(best, frame, mx + @out[0] * 0.08, my + @out[1] * 0.08, mz + @out[2] * 0.08, null, @out, Spatter, 0, 0.004, reach, Math.Min(1, 0.45 + WoundRecord.Wound.Or0(e.Cut) / 150), 0, time);
            return true;
        }

        /// <summary>marksPose: the marks put where his skin is drawn now (<paramref name="skin"/>), the greatest first, into <see cref="A"/>..<see cref="D"/>.</summary>
        public void Pose(in SkinPose skin, double time)
        {
            if (Count == 0 || skin.Frames == null)
            {
                Posed = 0;
                return;
            }
            float[] data = Data;
            int drawn = Math.Min(Count, Most);
            for (int index = 0; index < Count; index++) _order[index] = (byte)index;
            for (int index = 0; index < drawn; index++)
            {
                int at = _order[index] * Stride;
                int to = index * 4;
                ref SkinAnchor on = ref _on[_order[index]];
                if (!on.Lies(skin.Mesh)) on = SkinAnchor.Lay(skin, (int)data[at], Three(data, at + 1), Three(data, at + 4), Three(data, at + 7));
                on.Pose(skin, out D3 place, out D3 line, out D3 @out);
                Put(A, to, place);
                Put(B, to, line);
                Put(D, to, @out);
                double age = Math.Max(0, time - data[at + 15]);
                int kind = (int)data[at + 10];
                A[to + 3] = data[at + 11];
                B[to + 3] = kind;
                C[to] = data[at + 12];
                D[to + 3] = data[at + 16];
                double dry = Math.Min(1, Math.Max(0, (age - DryFrom) / (DryTo - DryFrom)));
                if (kind == Wound)
                {
                    C[to + 1] = (float)(data[at + 12] + data[at + 13] * (1 - JsMath.Exp(-(3 * age) / SoakSeconds)));
                    C[to + 2] = data[at + 14];
                    C[to + 3] = (float)dry;
                }
                else
                {
                    C[to + 1] = data[at + 13];
                    double up = Math.Min(1, age / BruiseSeconds);
                    C[to + 2] = (float)(data[at + 14] * (kind == Blunt ? 0.45 + 0.55 * up : 1));
                    C[to + 3] = (float)(kind == Spatter ? dry : up);
                }
            }
            Posed = drawn;
        }

        private static D3 Three(float[] from, int at) => new D3(from[at], from[at + 1], from[at + 2]);
        private static void Put(float[] into, int at, in D3 v) { into[at] = (float)v.X; into[at + 1] = (float)v.Y; into[at + 2] = (float)v.Z; }
    }
}
