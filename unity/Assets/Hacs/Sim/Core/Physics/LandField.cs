// T0 (DESIGN-TERRAIN.md section 2): one height field per place, the single source of the fought ground and of the drawn Terrain. A LandField is
// the .hland file read: ushort heights on a regular grid, double on the way out, laid under an open-air floor as fieldworks `ground`
// (WorldOptions.PlaceLand, at Worlds.ArenaOnItsGround) and sampled by the same Terrain.FieldHeight every other field of the works is. Nothing
// here is float32: ushort -> double is exact, so the sim stands on the same ground on every machine.
//
// File (little-endian): "HLND", u32 version (1), u32 nu, u32 nv, f64 cell (m), f64 originX, f64 originZ (the field's minimum corner), f64 range
// (m), f64 zero (m), then ushort[(nu + 1) * (nv + 1)] in the order FieldHeight indexes them (i + j * (nu + 1)).
// Height (m) = h16 * (range / 65535.0) - zero. The generator sets `zero` so the zone's mean height is 0, as EnvLie's mean is taken off.
using System;
using System.IO;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    public sealed class LandField
    {
        public const int Version = 1;
        public const int HeaderBytes = 56;
        public int Nu;
        public int Nv;
        /// <summary>The cell's side in metres.</summary>
        public double Cell;
        /// <summary>The field's minimum corner (x, z).</summary>
        public double OriginX;
        public double OriginZ;
        /// <summary>Metres that 65535 spans.</summary>
        public double Range;
        /// <summary>Metres subtracted from h16 * (Range / 65535).</summary>
        public double Zero;
        public ushort[] Samples;

        public double SizeX => Nu * Cell;
        public double SizeZ => Nv * Cell;

        /// <summary>The height of the sample at corner (i, j), in metres.</summary>
        public double HeightAt(int i, int j) => Samples[i + j * (Nu + 1)] * (Range / 65535.0) - Zero;

        /// <summary>Every corner's height, in FieldHeight's order.</summary>
        public double[] Heights()
        {
            var heights = new double[Samples.Length];
            double step = Range / 65535.0;
            for (int k = 0; k < heights.Length; k++) heights[k] = Samples[k] * step - Zero;
            return heights;
        }

        // The heights built once (the same maths as Heights()), rebuilt only if the field it was built from changed.
        private double[] _cache;
        private double _cacheRange, _cacheZero;
        private int _cacheLength;

        private double[] Cached()
        {
            if (_cache == null || _cacheLength != Samples.Length || _cacheRange != Range || _cacheZero != Zero)
            {
                _cache = Heights();
                _cacheRange = Range;
                _cacheZero = Zero;
                _cacheLength = Samples.Length;
            }
            return _cache;
        }

        /// <summary>The height at (x, z), as ReliefAt reads this field: 0 outside its box, else Terrain.FieldHeight on the corners.</summary>
        public double Sample(double x, double z)
        {
            if (x < OriginX || x > OriginX + SizeX || z < OriginZ || z > OriginZ + SizeZ) return 0;
            return Terrain.FieldHeight(Cached(), Nu, Nv, (x - OriginX) / SizeX, (z - OriginZ) / SizeZ);
        }

        /// <summary>Whether the field's box holds the floor (half sizes, about the world's origin) and <paramref name="margin"/> beyond it.</summary>
        public bool Covers(double halfX, double halfZ, double margin) =>
            OriginX <= -halfX - margin && OriginX + SizeX >= halfX + margin && OriginZ <= -halfZ - margin && OriginZ + SizeZ >= halfZ + margin;

        /// <summary>
        /// The field as fieldworks `ground` (Worlds' seam lays this where EnvLie.Of's field went). Base is 0 where EnvLie.Field's is the mean it took
        /// off (nothing in Physics reads Ground.Base). The seam does not level soft works as EnvLie.Levelled does: a land with mud or water must be
        /// made level there by its recipe.
        /// </summary>
        public Ground ToGround() => new Ground
        {
            At = new[] { OriginX + SizeX / 2, OriginZ + SizeZ / 2 },
            Size = new[] { SizeX, SizeZ },
            Cells = new double[] { Nu, Nv },
            Heights = Heights(),
            Base = 0,
        };

        public byte[] Write()
        {
            var bytes = new byte[HeaderBytes + Samples.Length * 2];
            using (var w = new BinaryWriter(new MemoryStream(bytes)))
            {
                w.Write((byte)'H'); w.Write((byte)'L'); w.Write((byte)'N'); w.Write((byte)'D');
                w.Write((uint)Version);
                w.Write((uint)Nu);
                w.Write((uint)Nv);
                w.Write(Cell);
                w.Write(OriginX);
                w.Write(OriginZ);
                w.Write(Range);
                w.Write(Zero);
                for (int k = 0; k < Samples.Length; k++) w.Write(Samples[k]);
            }
            return bytes;
        }

        public static LandField Read(byte[] bytes)
        {
            if (bytes == null || bytes.Length < HeaderBytes) throw new InvalidDataException(".hland: shorter than its header");
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                if (r.ReadByte() != 'H' || r.ReadByte() != 'L' || r.ReadByte() != 'N' || r.ReadByte() != 'D') throw new InvalidDataException(".hland: not HLND");
                uint version = r.ReadUInt32();
                if (version != Version) throw new InvalidDataException(".hland: version " + version + ", this reads " + Version);
                uint nu = r.ReadUInt32();
                uint nv = r.ReadUInt32();
                if (nu < 1 || nv < 1 || nu > 8192 || nv > 8192) throw new InvalidDataException(".hland: " + nu + " x " + nv + " cells");
                var field = new LandField { Nu = (int)nu, Nv = (int)nv, Cell = r.ReadDouble(), OriginX = r.ReadDouble(), OriginZ = r.ReadDouble(), Range = r.ReadDouble(), Zero = r.ReadDouble() };
                long count = (long)(nu + 1) * (nv + 1);
                if (bytes.Length != HeaderBytes + count * 2) throw new InvalidDataException(".hland: " + bytes.Length + " bytes, " + (HeaderBytes + count * 2) + " expected");
                if (!(field.Cell > 0) || !(field.Range > 0)) throw new InvalidDataException(".hland: cell and range must be positive");
                field.Samples = new ushort[count];
                for (long k = 0; k < count; k++) field.Samples[k] = r.ReadUInt16();
                return field;
            }
        }
    }
}
