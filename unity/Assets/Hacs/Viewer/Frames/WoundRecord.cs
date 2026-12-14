using System;
using System.Buffers.Binary;
using System.Collections.Generic;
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
    /// <para>Slice LS2: the record also grows live, from the sidecar's wounds packets (<see cref="LiveJsFrames.Wounds"/>: <see cref="BeginFrame"/> for each
    /// frame, <see cref="ApplyPacket"/> for its packet, unity/Tools~/live/PROTOCOL.md 0x87), the same records as the file's; <see cref="ToBytes"/> writes
    /// it as the file is written. It lives in the viewer's assembly (Frames/) for that; its namespace is FX-B's, as it was.</para>
    /// </summary>
    public sealed class WoundRecord
    {
        public const int Version = 1;
        public const int FlagWeapon = 1, FlagBleeds = 2, FlagSevered = 4, FlagHaft = 8, FlagBone = 16, FlagDeepCut = 32, FlagTrunk = 64;

        public string Key = "";
        public int Frames;
        /// <summary>Each fighter's blood (maiming.js bloodMl, ml).</summary>
        public double[] BloodMl;
        /// <summary>Each fighter's fighter.bloodLost at every frame (null: 0 throughout). Live, an array may be longer than <see cref="Frames"/>: read it with <see cref="LostAt"/>.</summary>
        public double[][] BloodLost;
        /// <summary>The wound events, in the record's order.</summary>
        public WoundList Events;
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

        /// <summary>The wound events in order, grown by amortised appends (a live bout adds a few per packet; an array copied each time was quadratic). Reads as the array did: Length, an index, foreach.</summary>
        public sealed class WoundList : IEnumerable<Wound>
        {
            private readonly List<Wound> _items;
            public WoundList(int capacity) { _items = new List<Wound>(capacity); }
            public int Length => _items.Count;
            public int Count => _items.Count;
            public Wound this[int index] => _items[index];
            public void Add(Wound wound) => _items.Add(wound);
            public List<Wound>.Enumerator GetEnumerator() => _items.GetEnumerator();
            IEnumerator<Wound> IEnumerable<Wound>.GetEnumerator() => _items.GetEnumerator();
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _items.GetEnumerator();
        }

        public sealed class Piece
        {
            public int Id, Owner, First;
            public string Joint = "", Side = "";
            public double Radius;
            public double[] Cut = new double[3];
            /// <summary>Per frame from <see cref="First"/>: x y z, then q x y z w (7 a frame). Live, longer than <see cref="Count"/> rows (room to grow).</summary>
            public double[] At;
            /// <summary>The rows (frames) of <see cref="At"/>.</summary>
            public int Count;
        }

        /// <summary>The blood lost of fighter <paramref name="f"/> at <paramref name="frame"/> (clamped).</summary>
        public double LostAt(int f, int frame)
        {
            double[] lost = BloodLost[f];
            if (lost == null) return 0;
            return lost[Math.Clamp(frame, 0, Math.Min(lost.Length, Frames) - 1)];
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
            w.Events = new WoundList(count);
            for (int i = 0; i < count; i++) w.Events.Add(ReadWound(raw, ref at));
            int pieces = U16(raw, ref at);
            w.Pieces = new Piece[pieces];
            for (int i = 0; i < pieces; i++)
            {
                Piece p = ReadPieceStatic(raw, ref at);
                p.First = (int)U32(raw, ref at);
                int n = (int)U32(raw, ref at);
                p.At = new double[n * 7];
                p.Count = n;
                for (int k = 0; k < p.At.Length; k++) p.At[k] = F64(raw, ref at);
                w.Pieces[i] = p;
            }
            if (at != raw.Length) throw new InvalidDataException($"wounds file: {raw.Length - at} bytes left over");
            return w;
        }

        /// <summary>One WNDS event record (hrpl.mjs writeWoundEvent: the file's and the live wounds packet's).</summary>
        private static Wound ReadWound(byte[] raw, ref int at)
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
            return d;
        }

        /// <summary>A piece's static record (hrpl.mjs writePieceStatic): u16 id, u16 owner, str joint, str side, f64 radius, f64 cut[3].</summary>
        private static Piece ReadPieceStatic(byte[] raw, ref int at)
        {
            var p = new Piece { Id = U16(raw, ref at) };
            p.Owner = U16(raw, ref at);
            p.Joint = Str(raw, ref at);
            p.Side = Str(raw, ref at);
            p.Radius = F64(raw, ref at);
            p.Cut = V3(raw, ref at);
            return p;
        }

        // ---- grown live (slice LS2): the sidecar's wounds packets

        private Dictionary<int, int> _pieceIndex;
        private double[] _held;

        /// <summary>An empty record to be grown from a live bout's packets (its men come with frame 0's packet).</summary>
        public static WoundRecord Live(string key) => new WoundRecord
        {
            Key = key ?? "", Frames = 0, BloodMl = Array.Empty<double>(), BloodLost = Array.Empty<double[]>(), Events = new WoundList(0), Pieces = Array.Empty<Piece>(),
            _pieceIndex = new Dictionary<int, int>(),
        };

        /// <summary>Frame <paramref name="frame"/> has come (its frame packet): each man's blood lost holds until a packet changes it.</summary>
        public void BeginFrame(int frame)
        {
            if (frame < Frames) return;
            Frames = frame + 1;
            for (int f = 0; f < BloodLost.Length; f++)
            {
                double[] lost = BloodLost[f];
                if (lost == null) continue;
                if (lost.Length < Frames) BloodLost[f] = lost = Grow(lost, Frames);
                lost[frame] = _held[f];
            }
        }

        /// <summary>
        /// A wounds packet's payload (PROTOCOL.md 0x87): u32 frame, u8 flags (1: start), (start) u16 men and each one's f64 bloodMl; u16 changed, each
        /// u16 man, f64 bloodLost; u16 events (WNDS records); u16 pieces, each u8 fresh, its static record (fresh) or u16 id, then f64 x[3], q[4].
        /// </summary>
        public void ApplyPacket(byte[] raw, int at, int end)
        {
            int frame = (int)U32(raw, ref at);
            int flags = raw[at++];
            BeginFrame(frame);
            if ((flags & 1) != 0)
            {
                int men = U16(raw, ref at);
                BloodMl = new double[men];
                for (int f = 0; f < men; f++) BloodMl[f] = F64(raw, ref at);
                BloodLost = new double[men][];
                _held = new double[men];
            }
            for (int n = U16(raw, ref at), i = 0; i < n; i++)
            {
                int f = U16(raw, ref at);
                double value = F64(raw, ref at);
                _held[f] = value;
                double[] lost = BloodLost[f];
                if (lost == null)
                {
                    // (none yet: 0 at every frame before; a man who never bleeds keeps none, as the file keeps none of him)
                    if (BitConverter.DoubleToInt64Bits(value) == 0) continue;
                    BloodLost[f] = lost = new double[Math.Max(64, Frames * 2)];
                }
                else if (lost.Length < Frames) BloodLost[f] = lost = Grow(lost, Frames);
                lost[frame] = value;
            }
            int events = U16(raw, ref at);
            if (events > 0)
            {
                for (int i = 0; i < events; i++) Events.Add(ReadWound(raw, ref at));
            }
            for (int n = U16(raw, ref at), i = 0; i < n; i++)
            {
                bool fresh = raw[at++] != 0;
                Piece piece;
                if (fresh)
                {
                    piece = ReadPieceStatic(raw, ref at);
                    piece.First = frame;
                    piece.At = new double[7 * 64];
                    _pieceIndex[piece.Id] = Pieces.Length;
                    var grown = new Piece[Pieces.Length + 1];
                    Array.Copy(Pieces, grown, Pieces.Length);
                    grown[Pieces.Length] = piece;
                    Pieces = grown;
                }
                else piece = Pieces[_pieceIndex[U16(raw, ref at)]];
                if ((piece.Count + 1) * 7 > piece.At.Length) piece.At = Grow(piece.At, piece.At.Length * 2);
                for (int k = 0; k < 7; k++) piece.At[piece.Count * 7 + k] = F64(raw, ref at);
                piece.Count++;
            }
            if (at != end) throw new InvalidDataException($"wounds packet of frame {frame}: {end - at} bytes left over");
        }

        private static double[] Grow(double[] values, int least)
        {
            var grown = new double[Math.Max(least, values.Length * 2)];
            Array.Copy(values, grown, values.Length);
            return grown;
        }

        /// <summary>The record's first <paramref name="frames"/> frames as the WNDS file's raw bytes (woundrecord.mjs writes them so, then gzips).</summary>
        public byte[] ToBytes(int frames)
        {
            frames = Math.Min(frames, Frames);
            var o = new MemoryStream();
            var w = new BinaryWriter(o);
            w.Write(Encoding.ASCII.GetBytes("WNDS"));
            w.Write((ushort)Version);
            WriteStr(w, Key);
            w.Write((uint)frames);
            w.Write((ushort)BloodMl.Length);
            for (int f = 0; f < BloodMl.Length; f++)
            {
                w.Write(BloodMl[f]);
                bool bleeds = false;
                for (int k = 0; k < frames && !bleeds; k++) bleeds = LostAt(f, k) != 0;
                w.Write((byte)(bleeds ? 1 : 0));
                if (bleeds) for (int k = 0; k < frames; k++) w.Write(LostAt(f, k));
            }
            int events = 0;
            foreach (Wound d in Events) if (d.Frame < frames) events++;
            w.Write((uint)events);
            foreach (Wound d in Events)
            {
                if (d.Frame >= frames) continue;
                w.Write((uint)d.Frame);
                WriteStr(w, d.Kind);
                w.Write((short)d.A);
                w.Write((short)d.B);
                foreach (double v in d.Point) w.Write(v);
                w.Write((byte)d.Flags);
                WriteStr(w, d.Target);
                foreach (double v in new[] { d.Cut, d.Pierce, d.Energy, d.Harm, d.Impulse, d.Speed, d.EdgeShare }) w.Write(v);
                w.Write((byte)((d.Normal != null ? 1 : 0) | (d.Edge != null ? 2 : 0) | (d.Travel != null ? 4 : 0)));
                foreach (double[] vector in new[] { d.Normal, d.Edge, d.Travel }) if (vector != null) foreach (double v in vector) w.Write(v);
                if (d.Kind == "severed")
                {
                    WriteStr(w, d.Joint);
                    WriteStr(w, d.Side);
                    w.Write((ushort)d.Debris);
                }
            }
            int pieces = 0;
            foreach (Piece p in Pieces) if (p.First < frames) pieces++;
            w.Write((ushort)pieces);
            foreach (Piece p in Pieces)
            {
                if (p.First >= frames) continue;
                w.Write((ushort)p.Id);
                w.Write((ushort)p.Owner);
                WriteStr(w, p.Joint);
                WriteStr(w, p.Side);
                w.Write(p.Radius);
                foreach (double v in p.Cut) w.Write(v);
                w.Write((uint)p.First);
                int rows = Math.Min(p.Count, frames - p.First);
                w.Write((uint)rows);
                for (int k = 0; k < rows * 7; k++) w.Write(p.At[k]);
            }
            w.Flush();
            return o.ToArray();
        }

        private static void WriteStr(BinaryWriter w, string s)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(s ?? "");
            w.Write((byte)bytes.Length);
            w.Write(bytes);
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
