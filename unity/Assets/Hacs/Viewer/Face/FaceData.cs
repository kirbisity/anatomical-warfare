using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Hacs.Viewer
{
    /// <summary>
    /// The head model's data (src/headgrid-data.js, faceheads-data.js, facebases-data.js, headrings-data.js and assets/faces/manifest.json),
    /// converted by unity/Tools~/gen-faces.mjs into Resources/hacs-faces.bytes (the format is written at the top of that script) and read here at
    /// the JS's own precision: lattice nodes and tables as the integers they are, everything else doubles.
    /// </summary>
    public sealed class FaceData
    {
        /// <summary>One sex's lattices (headlattice.js headLattice): the shares round and rows down the atlas, and each base head's half lattice and ground table.</summary>
        public sealed class Lattice
        {
            public double[] Dus, Rows;
            public string[] Names;
            /// <summary>Per base: the half lattice's points in head radii, rows x columns x 3, doubles (the int16 over the scale).</summary>
            public double[][] Half;
            /// <summary>Per base: the hair's ground table, (polars + 1) x azimuths, float32 as the JS's Float32Array.</summary>
            public float[][] Table;
        }

        public double[] Skull = new double[3];
        public double Scale;
        public int Polars, Azimuths;
        /// <summary>Male, female.</summary>
        public readonly Lattice[] Lattices = new Lattice[2];
        /// <summary>facebases.js FACE_BASES.</summary>
        public string[] Bases;
        /// <summary>Set id to its shares of the bases, male then female (arrays over <see cref="Bases"/>; a base not named has 0, as a missing key is); null where the set has none for the sex.</summary>
        public readonly Dictionary<string, double[][]> SetWeights = new Dictionary<string, double[][]>();
        public int HeadComponents, HeadRows, HeadColumns;
        public short[] HeadBasis;
        public readonly Dictionary<string, double[]> HeadCoefficients = new Dictionary<string, double[]>();
        /// <summary>Per sex, jaw, throat, above (headrings-data.js).</summary>
        public readonly double[][][] Rings = new double[2][][];
        public double Neutral;
        public int ThumbWidth, ThumbHeight;
        public string[] FaceIds, FaceSets;
        public bool[] FaceFemale;
        public byte[][] Thumbs;
        private Dictionary<string, int> _index;

        public int IndexOf(string id) => _index.TryGetValue(id, out int at) ? at : -1;

        private static FaceData _shared;
        private static readonly object SharedLock = new object();

        /// <summary>The data from the Resources asset, read once; null when the asset is missing (no photo heads then).</summary>
        public static FaceData Shared()
        {
            // (slice T1: Resources.Load is for the main thread, which the first call must be (BodyRenderer.BuildArmourAhead makes it first); later calls from any thread find it made)
            lock (SharedLock)
            {
                if (_shared != null) return _shared;
                var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("hacs-faces");
                if (asset == null) return null;
                _shared = Load(asset.bytes);
                return _shared;
            }
        }

        public static FaceData Load(byte[] file)
        {
            using (var gz = new GZipStream(new MemoryStream(file), CompressionMode.Decompress))
            using (var r = new BinaryReader(gz))
            {
                if (r.ReadByte() != 'H' || r.ReadByte() != 'F' || r.ReadByte() != 'A' || r.ReadByte() != 'C') throw new InvalidDataException("not a face data file");
                int version = r.ReadInt32();
                if (version != 1) throw new InvalidDataException("face data version " + version);
                var d = new FaceData();
                for (int k = 0; k < 3; k++) d.Skull[k] = r.ReadDouble();
                d.Scale = r.ReadDouble();
                d.Polars = r.ReadInt32();
                d.Azimuths = r.ReadInt32();
                for (int s = 0; s < 2; s++)
                {
                    var lat = new Lattice();
                    int columns = r.ReadInt32();
                    lat.Dus = Doubles(r, columns);
                    int rows = r.ReadInt32();
                    lat.Rows = Doubles(r, rows);
                    int count = r.ReadByte();
                    lat.Names = new string[count];
                    lat.Half = new double[count][];
                    lat.Table = new float[count][];
                    for (int b = 0; b < count; b++)
                    {
                        lat.Names[b] = Str(r);
                        var half = new double[rows * columns * 3];
                        for (int i = 0; i < half.Length; i++) half[i] = r.ReadInt16() / d.Scale;
                        lat.Half[b] = half;
                        var table = new float[(d.Polars + 1) * d.Azimuths];
                        for (int i = 0; i < table.Length; i++) table[i] = (float)(r.ReadUInt16() / d.Scale);
                        lat.Table[b] = table;
                    }
                    d.Lattices[s] = lat;
                }
                int bases = r.ReadByte();
                d.Bases = new string[bases];
                for (int b = 0; b < bases; b++) d.Bases[b] = Str(r);
                int sets = r.ReadUInt16();
                for (int i = 0; i < sets; i++)
                {
                    string id = Str(r);
                    var weights = new double[2][];
                    for (int s = 0; s < 2; s++)
                    {
                        int n = r.ReadByte();
                        weights[s] = new double[bases];
                        for (int k = 0; k < n; k++)
                        {
                            int at = r.ReadByte();
                            weights[s][at] = r.ReadDouble();
                        }
                    }
                    d.SetWeights[id] = weights;
                }
                d.HeadComponents = r.ReadInt32();
                d.HeadRows = r.ReadInt32();
                d.HeadColumns = r.ReadInt32();
                d.HeadBasis = new short[d.HeadComponents * d.HeadRows * d.HeadColumns * 3];
                for (int i = 0; i < d.HeadBasis.Length; i++) d.HeadBasis[i] = r.ReadInt16();
                int faces = r.ReadUInt16();
                for (int i = 0; i < faces; i++)
                {
                    string id = Str(r);
                    d.HeadCoefficients[id] = Doubles(r, d.HeadComponents);
                }
                for (int s = 0; s < 2; s++)
                {
                    d.Rings[s] = new double[3][];
                    for (int k = 0; k < 3; k++) d.Rings[s][k] = Doubles(r, r.ReadInt32());
                }
                d.Neutral = r.ReadDouble();
                d.ThumbWidth = r.ReadByte();
                d.ThumbHeight = r.ReadByte();
                int n2 = r.ReadUInt16();
                d.FaceIds = new string[n2];
                d.FaceSets = new string[n2];
                d.FaceFemale = new bool[n2];
                d.Thumbs = new byte[n2][];
                d._index = new Dictionary<string, int>(n2);
                for (int i = 0; i < n2; i++)
                {
                    d.FaceIds[i] = Str(r);
                    d.FaceSets[i] = Str(r);
                    d.FaceFemale[i] = r.ReadByte() != 0;
                    d.Thumbs[i] = r.ReadBytes(d.ThumbWidth * d.ThumbHeight * 3);
                    d._index[d.FaceIds[i]] = i;
                }
                return d;
            }
        }

        private static string Str(BinaryReader r)
        {
            int n = r.ReadByte();
            return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n));
        }

        private static double[] Doubles(BinaryReader r, int n)
        {
            var a = new double[n];
            for (int i = 0; i < n; i++) a[i] = r.ReadDouble();
            return a;
        }
    }
}
