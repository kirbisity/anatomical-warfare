using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Hacs.Viewer.Showcase.Blood
{
    /// <summary>
    /// A fight's wounds file (slice FX-B: Fx/Blood/Wounds/&lt;key&gt;.wounds.bytes, written by unity/Tools~/woundrecord.mjs, which says what each
    /// number is): what the page's blood and marks read of the fight that the replay's frames and events do not hold. Each man's blood (ml) and
    /// the share of it lost at every frame; each landed, blocked, bladeBlock and severed event with its numbers; each severed part's piece, where
    /// it flies. Every number is the JS's double, in the JS's axes (z not mirrored): the blood is worked in the page's axes and mirrored only
    /// where it is drawn. (A file beside the replay, not a block of it: HRPL stays at v11.)
    /// </summary>
    public sealed class WoundRecord
    {
        public const int Version = 1;
        public const int FlagWeapon = 1, FlagBleeds = 2, FlagSevered = 4, FlagHaft = 8, FlagBone = 16, FlagDeepCut = 32, FlagTrunk = 64;

        public string Key = "";
        public int Frames;
        /// <summary>Each fighter's blood (maiming.js bloodMl, ml).</summary>
        public double[] BloodMl;
        /// <summary>Each fighter's fighter.bloodLost at every frame (null: 0 throughout).</summary>
        public double[][] BloodLost;
        /// <summary>The wound events, in the record's order.</summary>
        public Wound[] Events;
        public Piece[] Pieces;

        public sealed class Wound
        {
            public int Frame;
            public string Kind = "";
            /// <summary>As the replay's events: attacker and defender (a severed event: the fighter, and -1).</summary>
            public int A, B;
            /// <summary>JS axes.</summary>
            public double[] Point = new double[3];
            public int Flags;
            public string Target = "";
            /// <summary>The event's cut, pierce, energy, harm, impulse, speed and edgeShare (NaN: it has none).</summary>
            public double Cut, Pierce, Energy, Harm, Impulse, Speed, EdgeShare;
            /// <summary>JS axes; null where the event has none.</summary>
            public double[] Normal, Edge, Travel;
            /// <summary>A severed event's joint and side, and its piece's debris id (65535: none).</summary>
            public string Joint = "", Side = "";
            public int Debris = 65535;
            public bool Has(int flag) => (Flags & flag) != 0;
            /// <summary>The page's `event.x ?? 0` of a number.</summary>
            public static double Or0(double value) => double.IsNaN(value) ? 0 : value;
        }

        public sealed class Piece
        {
            public int Id, Owner, First;
            public string Joint = "", Side = "";
            public double Radius;
            public double[] Cut = new double[3];
            /// <summary>Per frame from <see cref="First"/>: x y z, then q x y z w (7 a frame).</summary>
            public double[] At;
            public int Count => At.Length / 7;
        }

        /// <summary>The blood lost of fighter <paramref name="f"/> at <paramref name="frame"/> (clamped).</summary>
        public double LostAt(int f, int frame)
        {
            double[] lost = BloodLost[f];
            if (lost == null) return 0;
            return lost[Math.Clamp(frame, 0, lost.Length - 1)];
        }

        /// <summary>The wounds file of replay <paramref name="key"/> in <paramref name="folder"/>, or null when it has none.</summary>
        public static WoundRecord Load(string folder, string key)
        {
            string path = Path.Combine(folder, key + ".wounds.bytes");
            return File.Exists(path) ? FromBytes(File.ReadAllBytes(path)) : null;
        }

        public static WoundRecord FromBytes(byte[] file)
        {
            byte[] raw;
            using (var input = new GZipStream(new MemoryStream(file), CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                input.CopyTo(output);
                raw = output.ToArray();
            }
            int at = 0;
            if (raw.Length < 6 || raw[0] != 'W' || raw[1] != 'N' || raw[2] != 'D' || raw[3] != 'S') throw new InvalidDataException("not a wounds file");
            at = 4;
            int version = U16(raw, ref at);
            if (version != Version) throw new InvalidDataException($"wounds file v{version}, this reads v{Version}");
            var w = new WoundRecord { Key = Str(raw, ref at) };
            w.Frames = (int)U32(raw, ref at);
            int fighters = U16(raw, ref at);
            w.BloodMl = new double[fighters];
            w.BloodLost = new double[fighters][];
            for (int f = 0; f < fighters; f++)
            {
                w.BloodMl[f] = F64(raw, ref at);
                if (raw[at++] == 0) continue;
                var lost = new double[w.Frames];
                for (int k = 0; k < w.Frames; k++) lost[k] = F64(raw, ref at);
                w.BloodLost[f] = lost;
            }
            int count = (int)U32(raw, ref at);
            w.Events = new Wound[count];
            for (int i = 0; i < count; i++)
            {
                var d = new Wound { Frame = (int)U32(raw, ref at), Kind = Str(raw, ref at) };
                d.A = BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(at)); at += 2;
                d.B = BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(at)); at += 2;
                d.Point = V3(raw, ref at);
                d.Flags = raw[at++];
                d.Target = Str(raw, ref at);
                d.Cut = F64(raw, ref at); d.Pierce = F64(raw, ref at); d.Energy = F64(raw, ref at); d.Harm = F64(raw, ref at);
                d.Impulse = F64(raw, ref at); d.Speed = F64(raw, ref at); d.EdgeShare = F64(raw, ref at);
                int has = raw[at++];
                if ((has & 1) != 0) d.Normal = V3(raw, ref at);
                if ((has & 2) != 0) d.Edge = V3(raw, ref at);
                if ((has & 4) != 0) d.Travel = V3(raw, ref at);
                if (d.Kind == "severed")
                {
                    d.Joint = Str(raw, ref at);
                    d.Side = Str(raw, ref at);
                    d.Debris = U16(raw, ref at);
                }
                w.Events[i] = d;
            }
            int pieces = U16(raw, ref at);
            w.Pieces = new Piece[pieces];
            for (int i = 0; i < pieces; i++)
            {
                var p = new Piece { Id = U16(raw, ref at) };
                p.Owner = U16(raw, ref at);
                p.Joint = Str(raw, ref at);
                p.Side = Str(raw, ref at);
                p.Radius = F64(raw, ref at);
                p.Cut = V3(raw, ref at);
                p.First = (int)U32(raw, ref at);
                int n = (int)U32(raw, ref at);
                p.At = new double[n * 7];
                for (int k = 0; k < p.At.Length; k++) p.At[k] = F64(raw, ref at);
                w.Pieces[i] = p;
            }
            if (at != raw.Length) throw new InvalidDataException($"wounds file: {raw.Length - at} bytes left over");
            return w;
        }

        private static int U16(byte[] raw, ref int at) { int v = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(at)); at += 2; return v; }
        private static uint U32(byte[] raw, ref int at) { uint v = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(at)); at += 4; return v; }

        private static double F64(byte[] raw, ref int at)
        {
            double v = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(raw.AsSpan(at)));
            at += 8;
            return v;
        }

        private static double[] V3(byte[] raw, ref int at) => new[] { F64(raw, ref at), F64(raw, ref at), F64(raw, ref at) };

        private static string Str(byte[] raw, ref int at)
        {
            int n = raw[at++];
            string s = Encoding.UTF8.GetString(raw, at, n);
            at += n;
            return s;
        }
    }
}
