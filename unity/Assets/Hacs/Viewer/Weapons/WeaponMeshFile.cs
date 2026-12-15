using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Hacs.Viewer
{
    /// <summary>
    /// The meshes of the weapons and the shields (slice G6): the JS page's own, built by unity/Tools~/weaponbake.mjs from src/weaponview.js and written
    /// as Weapons/weaponmeshes.bytes (the format is documented at the top of that file). One mesh a kind, in the JS's axes (z not mirrored: that is
    /// <see cref="WeaponMeshes"/>' step), in the weapon's own frame: the grip at the origin, +y towards the point, the edge towards +z; a shield faces +z.
    /// This file reads the bytes and keeps them as arrays: it has no UnityEngine in it.
    /// </summary>
    public sealed class WeaponMeshFile
    {
        public const int Version = 1;

        /// <summary>One mesh: <see cref="Positions"/> and <see cref="Normals"/> three floats a vertex, <see cref="Rgba"/> four bytes (albedo; alpha 255: the side's colour tints it).</summary>
        public sealed class Entry
        {
            public string Key;
            /// <summary>0 a weapon, 1 a shield.</summary>
            public int Kind;
            /// <summary>What a painted shield is painted in when its wearer gives no colour (ARGB; 0: none).</summary>
            public uint DefaultTint;
            public int Vertices;
            public float[] Positions, Normals;
            public byte[] Rgba, Smooth, Metal;
            public int[] Indices;
            /// <summary>Where the mesh's arrays lie in the inflated file (positions to the last index), for a checksum of the bytes as they are stored.</summary>
            public int BodyAt, BodyLength;
        }

        private readonly Dictionary<string, int> _at = new Dictionary<string, int>();

        public Entry[] Entries { get; }
        /// <summary>The inflated file.</summary>
        public byte[] Raw { get; }

        public int IndexOf(string key, int kind) => _at.TryGetValue(Id(key, kind), out int at) ? at : -1;

        private static string Id(string key, int kind) => (kind == 0 ? "w:" : "s:") + key;

        public static WeaponMeshFile FromBytes(byte[] file)
        {
            using (LoadLap.Time("prepare: weapon mesh file read")) return Read(file);
        }

        private static WeaponMeshFile Read(byte[] file)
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
            return new WeaponMeshFile(raw);
        }

        private WeaponMeshFile(byte[] raw)
        {
            Raw = raw;
            if (raw.Length < 8 || raw[0] != 'H' || raw[1] != 'W' || raw[2] != 'M' || raw[3] != 'B') throw new InvalidDataException("not a weapon mesh file");
            int version = BitConverter.ToUInt16(raw, 4);
            if (version != Version) throw new InvalidDataException("weapon mesh file version " + version + ", this reads " + Version);
            int count = BitConverter.ToUInt16(raw, 6);
            int at = 8;
            Entries = new Entry[count];
            for (int m = 0; m < count; m++)
            {
                int n = raw[at++];
                var entry = new Entry { Key = Encoding.UTF8.GetString(raw, at, n) };
                at += n;
                entry.Kind = raw[at++];
                entry.DefaultTint = BitConverter.ToUInt32(raw, at); at += 4;
                int vertices = (int)BitConverter.ToUInt32(raw, at); at += 4;
                int indices = (int)BitConverter.ToUInt32(raw, at); at += 4;
                entry.Vertices = vertices;
                entry.BodyAt = at;
                entry.Positions = Floats(raw, ref at, vertices * 3);
                entry.Normals = Floats(raw, ref at, vertices * 3);
                entry.Rgba = Bytes(raw, ref at, vertices * 4);
                entry.Smooth = Bytes(raw, ref at, vertices);
                entry.Metal = Bytes(raw, ref at, vertices);
                entry.Indices = new int[indices];
                bool wide = vertices > 65535;
                for (int i = 0; i < indices; i++)
                {
                    if (wide) { entry.Indices[i] = (int)BitConverter.ToUInt32(raw, at); at += 4; }
                    else { entry.Indices[i] = BitConverter.ToUInt16(raw, at); at += 2; }
                }
                entry.BodyLength = at - entry.BodyAt;
                Entries[m] = entry;
                _at[Id(entry.Key, entry.Kind)] = m;
            }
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
}
