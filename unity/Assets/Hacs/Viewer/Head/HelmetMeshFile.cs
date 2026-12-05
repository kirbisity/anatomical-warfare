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

        public HelmetPiece[] Pieces { get; }
        /// <summary>The inflated file.</summary>
        public byte[] Raw { get; }

        public int IndexOf(string key) => _at.TryGetValue(key, out int at) ? at : -1;

        public static HelmetMeshFile FromBytes(byte[] file)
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
            return new HelmetMeshFile(raw);
        }

        private HelmetMeshFile(byte[] raw)
        {
            Raw = raw;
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
                piece.Vertices = vertices;
                piece.BodyAt = at;
                piece.Positions = Floats(raw, ref at, vertices * 3);
                piece.Normals = Floats(raw, ref at, vertices * 3);
                piece.Uv = Floats(raw, ref at, vertices * 2);
                piece.Rgba = Bytes(raw, ref at, vertices * 4);
                piece.Rough = Bytes(raw, ref at, vertices);
                piece.Metal = Bytes(raw, ref at, vertices);
                piece.Indices = new int[indices];
                bool wide = vertices > 65535;
                for (int i = 0; i < indices; i++)
                {
                    if (wide) { piece.Indices[i] = (int)BitConverter.ToUInt32(raw, at); at += 4; }
                    else { piece.Indices[i] = BitConverter.ToUInt16(raw, at); at += 2; }
                }
                piece.BodyLength = at - piece.BodyAt;
                if (piece.FitKind.Length > 0) { piece.Exact = new double[vertices * 3]; Buffer.BlockCopy(raw, at, piece.Exact, 0, vertices * 24); at += vertices * 24; }
                Pieces[m] = piece;
                _at[piece.Key] = m;
            }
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
        public double[] Exact { get { if (_exact == null) { _exact = new double[Positions.Length]; for (int i = 0; i < _exact.Length; i++) _exact[i] = Positions[i]; } return _exact; } set { _exact = value; } }
        private double[] _exact;
        /// <summary>The lacquer's 0xRRGGBB (mode 2).</summary>
        public uint MaskTint;
        public int Vertices;
        public float[] Positions, Normals, Uv;
        public byte[] Rgba, Rough, Metal;
        public int[] Indices;
        /// <summary>Where the arrays lie in the inflated file (positions to the last index), for a checksum of the bytes as they are stored.</summary>
        public int BodyAt, BodyLength;

        /// <summary>The man's key: what comes before the first ':'.</summary>
        public string Man => Key.Substring(0, Key.IndexOf(':'));
    }
}
