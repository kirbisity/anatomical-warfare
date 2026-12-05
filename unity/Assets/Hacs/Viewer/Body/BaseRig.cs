using System;
using System.IO;
using System.IO.Compression;

namespace Hacs.Viewer
{
    /// <summary>
    /// One sex's base mesh as src/basebody.js measures it (measureBaseBody, by loftbody.js baseRigOf), read from the file
    /// unity/Tools~/gen-basebody.mjs bakes (Resources/hacs-basebody.bytes; its header says what is in it and why). It is the same for every
    /// fighter of that sex: the points to place (their parts, blend, and coordinates on each part, on each of the family's builds), the drawn points
    /// (each a source, in its part's tile), the triangles, the mesh's own joints and the reference body's, the reference's rings along each part,
    /// and the model's bone-heat weights. Floats are the JS's Float32Arrays; doubles its numbers.
    /// </summary>
    public sealed class BaseRig
    {
        public const int PartCount = 10, Stops = 64, Joints = 15, Builds = 7;

        /// <summary>basebody.js BASE_BODY.axes' parts, in the order the rig lists them (measureBaseBody's `names`).</summary>
        public static readonly string[] Names = { "trunk", "neck", "lUpper", "lFore", "rUpper", "rFore", "lThigh", "lShin", "rThigh", "rShin" };
        public const int Trunk = 0, Neck = 1, LUpper = 2, LFore = 3, RUpper = 4, RFore = 5, LThigh = 6, LShin = 7, RThigh = 8, RShin = 9;

        public bool Female;
        /// <summary>The reference body's standing height (m): the model's.</summary>
        public double Height, Spacing;
        /// <summary>Each part's span of t: from, to (two doubles a part).</summary>
        public double[] Spans;
        /// <summary>The reference's rings along each part: [depth, width, offset] at the 65 stops of its span (PartCount x 65 x 3).</summary>
        public double[] RefRows;
        /// <summary>The mesh's joints (at the reference's height), and the reference's bind-pose joints, indexed by body.js P.</summary>
        public D3[] MeshJoints, RefJoints;

        public int Sources;
        public byte[] Part, Part2;
        public float[] Blend, Coords, Starved, Facing;
        /// <summary>Each of the family's builds: each source's coordinates on its two parts there (6 a source). Empty for the crowd's mesh.</summary>
        public float[][] BuildCoords;
        /// <summary>Each source's bone-heat weights: HeatStart[s]..HeatStart[s + 1] of HeatBone and HeatWeight (the model's bone, its weight), in the JS Map's order.</summary>
        public int[] HeatStart;
        public byte[] HeatBone;
        public double[] HeatWeight;

        public int Render;
        public int[] RenderSource;
        public byte[] RenderPart;
        public float[] RenderT, RenderAngle, RenderU;
        /// <summary>The drawn triangles (corners are drawn points).</summary>
        public int[] Triangles;
        /// <summary>Each part's first and last drawn point (the drawn points lie grouped by part).</summary>
        public int[] Ranges;
        /// <summary>The model's bones (basebody-data.js heatBones) as rig.js bone indices, -1 for its one trunk bone.</summary>
        public sbyte[] HeatBones;

        /// <summary>True for the crowd's mesh (loftbody.js baseRigOf(sex, true), basebody.js baseBodyMesh(sex, true)): fewer points, no family of builds, no bone-heat weights.</summary>
        public bool Crowd;

        private static BaseRig[] _shared, _sharedCrowd;
        private static readonly object SharedLock = new object();

        /// <summary>
        /// The two sexes' rigs from the baked Resources asset, read once; null when the asset is missing (the viewer then lofts the plain body).
        /// </summary>
        public static BaseRig[] Shared()
        {
            // (slice T1: made under a lock, first on the main thread, which Resources.Load needs)
            lock (SharedLock)
            {
                if (_shared != null) return _shared;
                var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("hacs-basebody");
                if (asset == null) return null;
                _shared = Load(asset.bytes);
                return _shared;
            }
        }

        /// <summary>The crowd's two rigs (male, female) from the baked Resources asset, read once; null when the asset is missing or has none (version 1).</summary>
        public static BaseRig[] SharedCrowd()
        {
            lock (SharedLock)
            {
                if (_sharedCrowd != null) return _sharedCrowd;
                var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("hacs-basebody");
                if (asset == null) return null;
                _sharedCrowd = LoadCrowd(asset.bytes);
                return _sharedCrowd;
            }
        }

        /// <summary>The fighter's two rigs (male, female) of a baked file.</summary>
        public static BaseRig[] Load(byte[] file) => ReadFile(file, false);

        /// <summary>The crowd's two rigs (male, female) of a baked file (version 2; null in a version 1 file).</summary>
        public static BaseRig[] LoadCrowd(byte[] file) => ReadFile(file, true);

        private static BaseRig[] ReadFile(byte[] file, bool crowd)
        {
            using (var gz = new GZipStream(new MemoryStream(file), CompressionMode.Decompress))
            using (var r = new BinaryReader(gz))
            {
                if (r.ReadByte() != 'H' || r.ReadByte() != 'B' || r.ReadByte() != 'B' || r.ReadByte() != 'D') throw new InvalidDataException("not a base body file");
                int version = r.ReadInt32();
                if (version != 1 && version != 2) throw new InvalidDataException("base body file version " + version);
                int meshes = r.ReadInt32();
                if (crowd && meshes < 4) return null;
                var rigs = new BaseRig[2];
                // (the meshes in the file's order: male, female, then (version 2) the crowd's male, female)
                for (int s = 0; s < meshes; s++)
                {
                    BaseRig rig = Read(r, s % 2 == 1, s >= 2);
                    if ((s >= 2) == crowd) rigs[s % 2] = rig;
                }
                return rigs;
            }
        }

        private static BaseRig Read(BinaryReader r, bool female, bool crowd)
        {
            var rig = new BaseRig { Female = female, Crowd = crowd, Height = r.ReadDouble(), Spacing = r.ReadDouble() };
            if (r.ReadByte() != PartCount) throw new InvalidDataException("parts");
            rig.Spans = Doubles(r, PartCount * 2);
            rig.RefRows = Doubles(r, PartCount * (Stops + 1) * 3);
            if (r.ReadByte() != Joints) throw new InvalidDataException("joints");
            rig.MeshJoints = Points(r);
            rig.RefJoints = Points(r);
            int n = rig.Sources = r.ReadInt32();
            rig.Part = r.ReadBytes(n);
            rig.Part2 = r.ReadBytes(n);
            rig.Blend = Floats(r, n);
            rig.Coords = Floats(r, n * 12);
            rig.Starved = Floats(r, n);
            rig.Facing = Floats(r, n * 6);
            int builds = r.ReadByte();
            if (builds != (crowd ? 0 : Builds)) throw new InvalidDataException("builds");
            rig.BuildCoords = new float[builds][];
            for (int b = 0; b < builds; b++) rig.BuildCoords[b] = Floats(r, n * 6);
            rig.HeatStart = new int[n + 1];
            var bones = new System.Collections.Generic.List<byte>(n * 4);
            var weights = new System.Collections.Generic.List<double>(n * 4);
            for (int s = 0; s < n; s++)
            {
                int count = r.ReadByte();
                for (int k = 0; k < count; k++) { bones.Add(r.ReadByte()); weights.Add(r.ReadDouble()); }
                rig.HeatStart[s + 1] = bones.Count;
            }
            rig.HeatBone = bones.ToArray();
            rig.HeatWeight = weights.ToArray();
            rig.Render = r.ReadInt32();
            int m = rig.Render;
            rig.RenderSource = Ints(r, m);
            rig.RenderPart = r.ReadBytes(m);
            rig.RenderT = Floats(r, m);
            rig.RenderAngle = Floats(r, m);
            rig.RenderU = Floats(r, m);
            rig.Triangles = Ints(r, r.ReadInt32());
            rig.Ranges = Ints(r, PartCount * 2);
            int heatBones = r.ReadByte();
            rig.HeatBones = new sbyte[heatBones];
            for (int k = 0; k < heatBones; k++) rig.HeatBones[k] = r.ReadSByte();
            return rig;
        }

        private static double[] Doubles(BinaryReader r, int n)
        {
            var a = new double[n];
            for (int i = 0; i < n; i++) a[i] = r.ReadDouble();
            return a;
        }

        private static D3[] Points(BinaryReader r)
        {
            var a = new D3[Joints];
            for (int i = 0; i < Joints; i++) a[i] = new D3(r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
            return a;
        }

        private static float[] Floats(BinaryReader r, int n)
        {
            var bytes = r.ReadBytes(n * 4);
            var a = new float[n];
            Buffer.BlockCopy(bytes, 0, a, 0, bytes.Length);
            return a;
        }

        private static int[] Ints(BinaryReader r, int n)
        {
            var bytes = r.ReadBytes(n * 4);
            var a = new int[n];
            Buffer.BlockCopy(bytes, 0, a, 0, bytes.Length);
            return a;
        }

        /// <summary>The ring (depth, width) of part <paramref name="part"/> in the reference at stop <paramref name="stop"/>.</summary>
        public double RefDepth(int part, int stop) => RefRows[(part * (Stops + 1) + stop) * 3];
        public double RefWidth(int part, int stop) => RefRows[(part * (Stops + 1) + stop) * 3 + 1];
    }

    /// <summary>
    /// What the base body needs of a man that the loft's ring makers hold (unity/Tools~/bodyrecord.mjs baseRecord says what each number is and
    /// where the source reads it): written into a replay's BASE block (HRPL v3) and the golden (Tests/Golden/basebody.json). Doubles.
    /// </summary>
    public sealed class BaseRecord
    {
        public const int ScalarCount = 7 + BaseRig.Builds + BaseRig.PartCount + 4;
        public double Apart, Across, WristToFist, Starve, Waste, NeckGirth, ShoulderKeep;
        /// <summary>The family of builds' weights (basebody.js BASE_BODY.family.builds' order).</summary>
        public readonly double[] Family = new double[BaseRig.Builds];
        /// <summary>How much of the modelled relief each part shows (<see cref="BaseRig.Names"/>' order).</summary>
        public readonly double[] Relief = new double[BaseRig.PartCount];
        /// <summary>The arm's forms' heights (m): upper arm muscle, upper arm joint, forearm muscle, forearm joint.</summary>
        public readonly double[] ArmForms = new double[4];
        /// <summary>His rings: [depth, width, offset] at the 65 stops of each part's span.</summary>
        public readonly double[] Rings = new double[BaseRig.PartCount * (BaseRig.Stops + 1) * 3];

        /// <summary>The scalars as the record writes them (apart, across, wristToFist, starve, waste, neckGirth, shoulderKeep, family, relief, armForms).</summary>
        public void SetScalars(double[] v)
        {
            Apart = v[0]; Across = v[1]; WristToFist = v[2]; Starve = v[3]; Waste = v[4]; NeckGirth = v[5]; ShoulderKeep = v[6];
            Array.Copy(v, 7, Family, 0, BaseRig.Builds);
            Array.Copy(v, 7 + BaseRig.Builds, Relief, 0, BaseRig.PartCount);
            Array.Copy(v, 7 + BaseRig.Builds + BaseRig.PartCount, ArmForms, 0, 4);
        }
    }
}
