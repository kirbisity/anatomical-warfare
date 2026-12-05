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
            /// <summary>R, G, B, A, straight alpha, top row first.</summary>
            public byte[] Rgba;
        }

        private readonly Dictionary<string, int> _at = new Dictionary<string, int>();

        public Image[] Images { get; }

        public Image Find(string name, int kind) => _at.TryGetValue(name + "/" + kind, out int at) ? Images[at] : null;

        public static HelmetSheetFile FromBytes(byte[] file)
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
            return new HelmetSheetFile(raw);
        }

        private HelmetSheetFile(byte[] raw)
        {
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
                image.Rgba = new byte[image.Width * image.Height * 4];
                Buffer.BlockCopy(raw, at, image.Rgba, 0, image.Rgba.Length);
                at += image.Rgba.Length;
                Images[i] = image;
                _at[image.Name + "/" + image.Kind] = i;
            }
        }
    }
}
