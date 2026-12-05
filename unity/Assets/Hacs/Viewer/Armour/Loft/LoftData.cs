using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Hacs.Viewer
{
    /// <summary>
    /// The data tables the lofted armour reads (src/loftbody.js LOFT, TOPS, FILLET; src/armourkinds.js ARMOR_KINDS, MAIL, SPLINTED_SHIN,
    /// SPLINTED_SLEEVE; every table of src/detailmaps.js), as the value trees the JS holds, read from Resources/hacs-loftdata.bytes that
    /// unity/Tools~/gen-loftdata.mjs writes (its header has the format). Values are <see cref="DressValue"/>s (the dress record's tree), in
    /// the JS's key order; a Set is an array.
    /// </summary>
    public sealed class LoftData
    {
        /// <summary>The object of the tables, by name ('LOFT', 'TOPS', ...).</summary>
        public readonly DressValue Tables;

        public DressValue Loft => Tables.Get("LOFT");
        public DressValue Tops => Tables.Get("TOPS");
        public DressValue Fillet => Tables.Get("FILLET");
        public DressValue ArmorKinds => Tables.Get("ARMOR_KINDS");

        private LoftData(DressValue tables) { Tables = tables; }

        private static LoftData _shared;
        private static readonly object SharedLock = new object();

        /// <summary>The tables of the baked Resources asset, read once.</summary>
        public static LoftData Shared
        {
            get
            {
                // (slice T1: under a lock, the first call on the main thread, which Resources.Load needs; the worker threads of the armour's build find it made)
                lock (SharedLock)
                {
                    if (_shared != null) return _shared;
                    var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("hacs-loftdata");
                    if (asset == null) throw new InvalidDataException("Resources/hacs-loftdata.bytes is missing (node unity/Tools~/gen-loftdata.mjs writes it)");
                    return _shared = Read(asset.bytes);
                }
            }
        }

        /// <summary>Reads the file (gzip of "HLFT", u32 version 1, then one value).</summary>
        public static LoftData Read(byte[] file)
        {
            byte[] raw;
            using (var gz = new GZipStream(new MemoryStream(file), CompressionMode.Decompress))
            using (var all = new MemoryStream())
            {
                gz.CopyTo(all);
                raw = all.ToArray();
            }
            if (raw.Length < 8 || raw[0] != 'H' || raw[1] != 'L' || raw[2] != 'F' || raw[3] != 'T') throw new InvalidDataException("not a loft data file");
            if (BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(4)) != 1) throw new InvalidDataException("a loft data file of another version");
            int at = 8;
            DressValue tables = ReadValue(raw, ref at, 0);
            if (at != raw.Length) throw new InvalidDataException("the loft data file has bytes after its tables");
            return new LoftData(tables);
        }

        private static DressValue ReadValue(byte[] b, ref int at, int depth)
        {
            if (depth > 64) throw new InvalidDataException("the loft data nests too deep");
            int tag = b[at++];
            switch (tag)
            {
                case 0: return DressValue.Null;
                case 1: return new DressValue(DressKind.False);
                case 2: return new DressValue(DressKind.True);
                case 3:
                {
                    var v = new DressValue(DressKind.Number) { Number = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(b.AsSpan(at))) };
                    at += 8;
                    return v;
                }
                case 4:
                {
                    int n = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
                    at += 2;
                    var v = new DressValue(DressKind.String) { Text = Encoding.UTF8.GetString(b, at, n) };
                    at += n;
                    return v;
                }
                case 5:
                {
                    int n = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
                    at += 2;
                    var v = new DressValue(DressKind.Array) { Items = new DressValue[n] };
                    for (int i = 0; i < n; i++) v.Items[i] = ReadValue(b, ref at, depth + 1);
                    return v;
                }
                case 6:
                {
                    int n = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
                    at += 2;
                    var v = new DressValue(DressKind.Object) { Items = new DressValue[n], Keys = new string[n] };
                    for (int i = 0; i < n; i++)
                    {
                        int k = b[at++];
                        v.Keys[i] = Encoding.UTF8.GetString(b, at, k);
                        at += k;
                        v.Items[i] = ReadValue(b, ref at, depth + 1);
                    }
                    return v;
                }
                default: throw new InvalidDataException("the loft data has a value tagged " + tag);
            }
        }
    }
}
