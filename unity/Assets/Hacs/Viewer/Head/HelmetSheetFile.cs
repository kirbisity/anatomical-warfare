using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Hacs.Viewer
{
    /// <summary>
    /// The helmets' sheets (slice G4-W2): the page's WebP atlases (albedo, normal, orm) decoded to raw RGBA by unity/Tools~/convert-helmsheets.mjs with Windows' own WebP
    /// codec, as Resources/hacs-helmsheets.bytes. WIC's decoder is not Chrome's: a pixel may differ in its last bit from the page's. Reads the bytes into arrays; no UnityEngine.
    /// </summary>
    public sealed class HelmetSheetFile
    {
        public const int Version = 1;
        public const int Albedo = 0, Normal = 1, Orm = 2;

        public sealed class Image
        {
            public string Name;
            public int Kind, Width, Height;
            /// <summary>R, G, B, A, straight alpha, top row first (round 22: a lazy file's read the first time it is asked for).</summary>
            public byte[] Rgba { get { Owner?.Load(this); return _rgba; } set { Owner = null; _rgba = value; } }
            private byte[] _rgba;
            internal volatile HelmetSheetFile Owner;
            internal int At;
            internal HelmetSheetFile Lazy;
            /// <summary>(round 22) A lazy file's image: its pixels let go (a texture made of them), read again from the file if asked for; an eager file's kept.</summary>
            public void Release() { if (Lazy != null) { _rgba = null; Owner = Lazy; } }
            internal void Read(byte[] raw) { _rgba = new byte[Width * Height * 4]; Buffer.BlockCopy(raw, At, _rgba, 0, _rgba.Length); Owner = null; }
        }

        private readonly Dictionary<string, int> _at = new Dictionary<string, int>();

        public Image[] Images { get; }

        public Image Find(string name, int kind) => _at.TryGetValue(name + "/" + kind, out int at) ? Images[at] : null;

        public static HelmetSheetFile FromBytes(byte[] file) => FromBytes(file, false);

        /// <summary>
        /// (round 22, the Mono heap) <paramref name="lazy"/>: the images' names and sizes read now, each one's pixels the first time they are asked for (a
        /// sheet's texture made), from the file kept as it came (gzip), inflated for the reads and let go when idle (<see cref="SettleIfIdle"/>).
        /// </summary>
        public static HelmetSheetFile FromBytes(byte[] file, bool lazy)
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
            return new HelmetSheetFile(raw, lazy && !ReferenceEquals(raw, file) ? file : null);
        }

        private readonly byte[] _packed;
        private byte[] _inflated;
        private int _idle;
        private readonly object _gate = new object();

        internal void Load(Image image)
        {
            lock (_gate)
            {
                if (image.Owner == null) return;
                if (_inflated == null)
                {
                    using var input = new MemoryStream(_packed);
                    using var gzip = new GZipStream(input, CompressionMode.Decompress);
                    using var output = new MemoryStream();
                    gzip.CopyTo(output);
                    _inflated = output.ToArray();
                }
                image.Read(_inflated);
                _idle = 0;
            }
        }

        /// <summary>A frame gone by: the inflated file let go once <paramref name="frames"/> frames have passed with no image read.</summary>
        public void SettleIfIdle(int frames = 120)
        {
            if (_inflated == null) return;
            if (++_idle > frames) lock (_gate) { _inflated = null; _idle = 0; }
        }

        private HelmetSheetFile(byte[] raw, byte[] packed)
        {
            if (packed != null) { _packed = packed; _inflated = raw; }
            if (raw.Length < 8 || raw[0] != 'H' || raw[1] != 'H' || raw[2] != 'S' || raw[3] != 'B') throw new InvalidDataException("not a helmet sheet file");
            int version = BitConverter.ToUInt16(raw, 4);
            if (version != Version) throw new InvalidDataException("helmet sheet file version " + version + ", this reads " + Version);
            int count = BitConverter.ToUInt16(raw, 6);
            int at = 8;
            Images = new Image[count];
            for (int i = 0; i < count; i++)
            {
                int n = raw[at++];
                var image = new Image { Name = Encoding.UTF8.GetString(raw, at, n) };
                at += n;
                image.Kind = raw[at++];
                image.Width = BitConverter.ToUInt16(raw, at); at += 2;
                image.Height = BitConverter.ToUInt16(raw, at); at += 2;
                image.At = at;
                if (packed != null) image.Owner = image.Lazy = this;
                else image.Read(raw);
                at += image.Width * image.Height * 4;
                Images[i] = image;
                _at[image.Name + "/" + image.Kind] = i;
            }
        }
    }
}
