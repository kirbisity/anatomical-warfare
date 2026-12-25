using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Hacs.Viewer
{
    /// <summary>
    /// The meshes of the helmets, plumes, crests and scabbards (slice G4-W2): the JS page's own, built by unity/Tools~/helmetbake.mjs from src/wardrobe.js (buildHeadgear,
    /// buildHeadProp, buildSwinging) and written as Resources/hacs-helmets.bytes (the format is documented at the top of that file). A man's pieces are in the frame of what
    /// carries them (<see cref="HelmetPiece.Anchor"/>: the head's group or the hips'), in the JS's axes (z not mirrored: <see cref="HelmetMeshes"/>' step).
    /// This file reads the bytes and keeps them as arrays: it has no UnityEngine in it.
    /// </summary>
    public sealed class HelmetMeshFile
    {
        public const int Version = 2;
        public const int AnchorHead = 0, AnchorHips = 1;
        /// <summary>How a piece is lit: plain (vertex albedo), a helmet's sheet, a lacquered war mask, a steel war mask.</summary>
        public const int ModePlain = 0, ModeSheet = 1, ModeLacquer = 2, ModeSteelMask = 3;

        private readonly Dictionary<string, int> _at = new Dictionary<string, int>();

        public HelmetPiece[] Pieces { get; private set; }
        /// <summary>The inflated file (round 22: null unless asked for, <c>keepRaw</c>; every piece's arrays are copied out of it, and on the Mono heap
        /// it was the looks' 64 MB and the replays' helmets' 44 MB again, scanned at every collection; the tests that hash the bytes keep it).</summary>
        public byte[] Raw { get; }

        /// <summary>A piece made in code (<see cref="MadeHeads"/>) put after the file's own, before anything has counted them; its index.</summary>
        internal int Add(HelmetPiece piece)
        {
            int at = Pieces.Length;
            HelmetPiece[] all = Pieces;
            Array.Resize(ref all, at + 1);
            all[at] = piece;
            piece.Index = at;
            Pieces = all;
            _at[piece.Key] = at;
            return at;
        }

        public int IndexOf(string key) => _at.TryGetValue(key, out int at) ? at : -1;

        public static HelmetMeshFile FromBytes(byte[] file, bool keepRaw = true) => FromBytes(file, keepRaw, false);

        /// <summary>
        /// (round 22, the Mono heap) <paramref name="lazy"/>: the pieces' keys, groups and fit blocks read now, their arrays (positions to the exact points)
        /// read from the file the first time a piece's are asked for. The file is kept as it came (gzip, a third the size); inflated for the reads and let go
        /// at <see cref="Settle"/>. A battle whose men have none of the file's pieces (a custom battle's men wear the looks) never holds them.
        /// </summary>
        public static HelmetMeshFile FromBytes(byte[] file, bool keepRaw, bool lazy)
        {
            byte[] raw;
            if (file.Length > 18 && file[0] == 0x1f && file[1] == 0x8b)
            {
                using var input = new MemoryStream(file);
                using var gzip = new GZipStream(input, CompressionMode.Decompress);
                using var output = new MemoryStream();
                gzip.CopyTo(output);
                raw = output.ToArray();
            }
            else raw = file;
            return new HelmetMeshFile(raw, keepRaw, lazy ? file : null);
        }

        private byte[] _packed;
        /// <summary>
        /// (round 23) Where a lazy file's packed bytes can be had again (the Resources asset): set, <see cref="Settle"/> lets the packed copy go too,
        /// and a piece read later fetches it again.
        /// </summary>
        public Func<byte[]> PackedAgain;
        private byte[] _inflated;
        private readonly object _gate = new object();

        /// <summary>Let go of the inflated file a lazy file holds while its pieces are read (a battle's men bound); read again if a piece is asked for later.</summary>
        public void Settle() { lock (_gate) { _inflated = null; _idle = 0; if (PackedAgain != null && _packed != null) _packed = null; } }

        /// <summary>
        /// (mac/crowdlooks) The packed file taken back now, on this thread, if <see cref="Settle"/> let it go: <see cref="PackedAgain"/> reads Resources, which
        /// is the main thread's alone, and the pieces may next be read on workers (HelmetLooks.Warm). A second battle's open (after the menu's backdrop fight
        /// settled the file) read it on a worker: "Load can only be called from the main thread", and the battle's viewer never opened.
        /// </summary>
        public void Unsettle() { lock (_gate) { if (_packed == null && _inflated == null && PackedAgain != null) _packed = PackedAgain(); } }

        private int _idle;
        /// <summary>A frame gone by (HelmetDresser.Draw): the inflated file let go once <paramref name="frames"/> frames have passed with no piece read, so the
        /// men bound over a fight's first frames read it once, not a frame each.</summary>
        public void SettleIfIdle(int frames = 120)
        {
            if (_inflated == null) return;
            if (++_idle > frames) Settle();
        }

        /// <summary>
        /// (round 23) Run once on each piece of a lazy file as it is read, before any reader sees it (HelmetLooks: its paint, and HelmetLookDress's finish),
        /// on the reading thread, the piece locked: so a piece is dressed on its first use, and only the pieces a battle uses are.
        /// </summary>
        internal Action<HelmetPiece> Dress;

        /// <summary>Read a piece's arrays from the inflated file (inflated again if it was let go).</summary>
        internal void Load(HelmetPiece piece)
        {
            lock (_gate)
            {
                if (_inflated == null)
                {
                    using var input = new MemoryStream(_packed ?? PackedAgain());
                    using var gzip = new GZipStream(input, CompressionMode.Decompress);
                    using var output = new MemoryStream();
                    gzip.CopyTo(output);
                    _inflated = output.ToArray();
                }
                ReadBody(_inflated, piece);
                _idle = 0;
            }
        }

        private HelmetMeshFile(byte[] raw, bool keepRaw, byte[] packed)
        {
            Raw = keepRaw ? raw : null;
            // (lazy only where the file came packed: an unpacked one is its own inflated form, nothing to gain)
            bool lazy = packed != null && !ReferenceEquals(packed, raw);
            if (lazy) { _packed = packed; _inflated = raw; }
            if (raw.Length < 8 || raw[0] != 'H' || raw[1] != 'H' || raw[2] != 'M' || raw[3] != 'B') throw new InvalidDataException("not a helmet mesh file");
            int version = BitConverter.ToUInt16(raw, 4);
            if (version != Version) throw new InvalidDataException("helmet mesh file version " + version + ", this reads " + Version);
            int count = BitConverter.ToUInt16(raw, 6);
            int at = 8;
            Pieces = new HelmetPiece[count];
            for (int m = 0; m < count; m++)
            {
                var piece = new HelmetPiece { Key = Str(raw, ref at), Group = Str(raw, ref at), Sheet = Str(raw, ref at) };
                piece.Anchor = raw[at++];
                piece.Mode = raw[at++];
                piece.Relief = raw[at++];
                piece.Flags = raw[at++];
                piece.MaskTint = BitConverter.ToUInt32(raw, at); at += 4;
                int vertices = (int)BitConverter.ToUInt32(raw, at); at += 4;
                piece.FitKind = Str(raw, ref at);
                piece.Origin = Doubles(raw, ref at, 3);
                piece.Span = Doubles(raw, ref at, 3);
                piece.MaskPoint = Floats(raw, ref at, 3);
                piece.MaskAxis = Floats(raw, ref at, 3);
                piece.Breadth = BitConverter.ToDouble(raw, at); at += 8;
                int indices = (int)BitConverter.ToUInt32(raw, at); at += 4;
                piece.VerticesRead = vertices;
                piece.Index = m;
                piece.IndexCount = indices;
                piece.BodyAt = at;
                bool wide = vertices > 65535;
                piece.BodyLength = vertices * (12 + 12 + 8 + 4 + 1 + 1) + indices * (wide ? 4 : 2);
                if (lazy) piece.Owner = this;
                else ReadBody(raw, piece);
                at = piece.BodyAt + piece.BodyLength + (piece.FitKind.Length > 0 ? vertices * 24 : 0);
                Pieces[m] = piece;
                _at[piece.Key] = m;
            }
        }

        /// <summary>A piece's arrays, from its place in the inflated file.</summary>
        private static void ReadBody(byte[] raw, HelmetPiece piece)
        {
            int at = piece.BodyAt, vertices = piece.VerticesRead, indices = piece.IndexCount;
            piece.PositionsRead = Floats(raw, ref at, vertices * 3);
            piece.NormalsRead = Floats(raw, ref at, vertices * 3);
            piece.UvRead = Floats(raw, ref at, vertices * 2);
            piece.RgbaRead = Bytes(raw, ref at, vertices * 4);
            piece.RoughRead = Bytes(raw, ref at, vertices);
            piece.MetalRead = Bytes(raw, ref at, vertices);
            var list = new int[indices];
            bool wide = vertices > 65535;
            for (int i = 0; i < indices; i++)
            {
                if (wide) { list[i] = (int)BitConverter.ToUInt32(raw, at); at += 4; }
                else { list[i] = BitConverter.ToUInt16(raw, at); at += 2; }
            }
            piece.IndicesRead = list;
            if (piece.FitKind.Length > 0) { var exact = new double[vertices * 3]; Buffer.BlockCopy(raw, at, exact, 0, vertices * 24); piece.ExactRead = exact; }
        }

        private static string Str(byte[] raw, ref int at)
        {
            int n = raw[at++];
            string text = Encoding.UTF8.GetString(raw, at, n);
            at += n;
            return text;
        }

        private static double[] Doubles(byte[] raw, ref int at, int count)
        {
            var values = new double[count];
            Buffer.BlockCopy(raw, at, values, 0, count * 8);
            at += count * 8;
            return values;
        }

        private static float[] Floats(byte[] raw, ref int at, int count)
        {
            var values = new float[count];
            Buffer.BlockCopy(raw, at, values, 0, count * 4);
            at += count * 4;
            return values;
        }

        private static byte[] Bytes(byte[] raw, ref int at, int count)
        {
            var values = new byte[count];
            Buffer.BlockCopy(raw, at, values, 0, count);
            at += count;
            return values;
        }
    }

    /// <summary>
    /// One baked piece: a man's group (a helmet, a prop, the scabbard, one hilt) lit one way, in its anchor's frame. <see cref="Positions"/> and <see cref="Normals"/> are
    /// three floats a vertex, <see cref="Uv"/> two, <see cref="Rgba"/> four bytes (albedo; alpha 255: a back face of a double-sided material, for the war masks'
    /// inside), <see cref="Rough"/> the roughness times 100 and <see cref="Metal"/> the metalness times 255.
    /// </summary>
    public sealed class HelmetPiece
    {
        /// <summary>"duel/0:headgear:0": the man, the group, the nth piece of that group.</summary>
        public string Key, Group, Sheet;
        public int Anchor, Mode, Relief, Flags;
        /// <summary>Whether the normal map's alpha below 0.5 is cut away (flag bit 0; a war mask always cuts).</summary>
        public bool Cut => (Flags & 1) != 0;
        /// <summary>Flag bit 1: a war mask (menpo.js: moved by itself to stand clear of the face); bit 2: a piece set on one (a hook, the moustache); bit 3: it hangs (`userData.hangs`: a coif, an aventail, a plume); bit 4: the helmet is `fitted` to the game's head (render.js:2800).</summary>
        public bool WarMask => (Flags & 2) != 0;
        public bool MaskPiece => (Flags & 4) != 0;
        public bool Hangs => (Flags & 8) != 0;
        public bool Fitted => (Flags & 16) != 0;
        /// <summary>Flag bit 5: made from an InstancedMesh (the fit measures such a mesh's base geometry once, at its own matrix, never its instances: it leaves the piece out).</summary>
        public bool Instanced => (Flags & 32) != 0;
        /// <summary>The fit block (slice G4-W2b): the group's kind for headfit.js (<c>HEAD_FIT.kinds</c>), its position and scale in the head's frame (the helmet's is HELM_SPAN), the mask object's point and x axis in the group's frame, and HELM_HEAD_BREADTH.</summary>
        public string FitKind;
        public double[] Origin, Span;
        public float[] MaskPoint, MaskAxis;
        public double Breadth;
        /// <summary>The points as the page reads them (double, the head's frame) of a piece the fit moves; else the float32 ones.</summary>
        public double[] Exact { get { Ensure(); if (_exact == null) { _exact = new double[Positions.Length]; for (int i = 0; i < _exact.Length; i++) _exact[i] = Positions[i]; } return _exact; } set { Ensure(); _exact = value; } }
        private double[] _exact;
        /// <summary>The lacquer's 0xRRGGBB (mode 2).</summary>
        public uint MaskTint;
        /// <summary>The points (a dressed piece's, with its decals).</summary>
        public int Vertices { get { Ensure(); return _vertices; } set { Ensure(); _vertices = value; } }
        private int _vertices;
        internal int VerticesRead { get => _vertices; set => _vertices = value; }
        // (round 22) a lazy file's piece: its arrays read from the file the first time one is asked for (HelmetMeshFile.Load); null once read
        internal volatile HelmetMeshFile Owner;
        internal int IndexCount;
        private float[] _positions, _normals, _uv;
        private byte[] _rgba, _rough, _metal;
        private int[] _indices;
        internal int Index;
        private bool _reading;
        private void Ensure() { if (Owner != null) Read(); }
        /// <summary>(round 23) Read a lazy file's piece now (and dress it: <see cref="HelmetMeshFile.Dress"/>), for a worker to warm it before a frame asks.</summary>
        public void Read()
        {
            if (Owner == null) return;
            lock (this)
            {
                HelmetMeshFile owner = Owner;
                if (owner == null || _reading) return; // (_reading: this thread, inside its own read and dress)
                _reading = true;
                try
                {
                    owner.Load(this);
                    owner.Dress?.Invoke(this);
                    Owner = null;
                }
                finally { _reading = false; }
            }
        }
        /// <summary>Whether a lazy file's piece is still unread.</summary>
        public bool Unread => Owner != null;
        internal float[] PositionsRead { set => _positions = value; }
        internal float[] NormalsRead { set => _normals = value; }
        internal float[] UvRead { set => _uv = value; }
        internal byte[] RgbaRead { set => _rgba = value; }
        internal byte[] RoughRead { set => _rough = value; }
        internal byte[] MetalRead { set => _metal = value; }
        internal int[] IndicesRead { set => _indices = value; }
        internal double[] ExactRead { set => _exact = value; }
        public float[] Positions { get { Ensure(); return _positions; } set { Ensure(); _positions = value; } }
        public float[] Normals { get { Ensure(); return _normals; } set { Ensure(); _normals = value; } }
        public float[] Uv { get { Ensure(); return _uv; } set { Ensure(); _uv = value; } }
        public byte[] Rgba { get { Ensure(); return _rgba; } set { Ensure(); _rgba = value; } }
        public byte[] Rough { get { Ensure(); return _rough; } set { Ensure(); _rough = value; } }
        public byte[] Metal { get { Ensure(); return _metal; } set { Ensure(); _metal = value; } }
        public int[] Indices { get { Ensure(); return _indices; } set { Ensure(); _indices = value; } }
        /// <summary>Where the arrays lie in the inflated file (positions to the last index), for a checksum of the bytes as they are stored.</summary>
        public int BodyAt, BodyLength;

        /// <summary>The man's key: what comes before the first ':'.</summary>
        public string Man => Key.Substring(0, Key.IndexOf(':'));
    }
}
