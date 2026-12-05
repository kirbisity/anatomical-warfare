using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Hacs.Viewer
{
    /// <summary>
    /// One piece of a horse's tack or bard as the page's builder made it (horsemesh.js finishPart): soft (hide-coloured leather, cloth, hair), metal (steel and
    /// iron) or a detail-mapped shell wearing a tile (the bard's plates), in its part's own frame (<see cref="TackFile.Parts"/>), the JS axes, float32.
    /// </summary>
    public sealed class TackPiece
    {
        public int Part, Kind;
        public string Tile = "";
        public int Vertices;
        public float[] Positions, Normals, Colours, Uvs;
        public int[] Indices;
    }

    /// <summary>A baked horse model's tack: its pieces and the numbers its hair, stirrups and reins are moved by (horsetackbake.mjs).</summary>
    public sealed class TackModel
    {
        public string Key;
        /// <summary>1: the mane is hidden (a bard over the crest), 2: it wears a cloth trapper (not drawn), 4: caparison.</summary>
        public int Flags;
        public double[] Numbers;
        public TackPiece[] Pieces;

        // ---- the rig's numbers, in the order horsetackbake.mjs numbersOf writes them
        public double Withers => Numbers[0];
        public double NeckPivotX => Numbers[1];
        public double NeckPivotY => Numbers[2];
        public double NeckPivotZ => Numbers[3];
        public double PollX => Numbers[4];
        public double PollY => Numbers[5];
        public double PollZ => Numbers[6];
        public double TailRootX => Numbers[7];
        public double TailRootY => Numbers[8];
        public double TailLength => Numbers[9];
        public double TailLift => Numbers[10];
        /// <summary>rig.tailCarriage[0..4].</summary>
        public double Carriage(int k) => Numbers[11 + k];
        /// <summary>rig.bit (from the poll), rig.saddle.bar, rig.saddle.pommel (x, y), rig.stirrupDrop.</summary>
        public double Bit(int axis) => Numbers[16 + axis];
        public double Bar(int axis) => Numbers[19 + axis];
        public double PommelX => Numbers[22];
        public double PommelY => Numbers[23];
        public double StirrupDrop => Numbers[24];
        public double ManeSide => Numbers[25];
        public double ManeUpright => Numbers[26];
        public double ManeColour(int k) => Numbers[27 + k];
        public double TailColour(int k) => Numbers[30 + k];
        public int Tufts => (int)Numbers[33];
        /// <summary>Tuft k's number j: base x, base y, t, hw, depth, length, width, phase.</summary>
        public double Tuft(int k, int j) => Numbers[34 + k * 8 + j];

        public bool ManeHidden => (Flags & 1) != 0;
        public bool Trapper => (Flags & 2) != 0;
    }

    /// <summary>The baked tack of the horses a build has (Resources/hacs-horsetack.bytes, unity/Tools~/horsetackbake.mjs), by the page's model key.</summary>
    public sealed class TackFile
    {
        public static readonly string[] Parts = { "body", "neck", "head", "ear", "stirrupRing", "stirrupTread", "stirrupLeather" };
        public const int Body = 0, Neck = 1, Head = 2, Ear = 3, StirrupRing = 4, StirrupTread = 5, StirrupLeather = 6;
        public const int Soft = 0, Metal = 1, Detail = 2;

        public readonly TackModel[] Models;
        private readonly Dictionary<string, TackModel> _byKey = new Dictionary<string, TackModel>();

        private TackFile(TackModel[] models)
        {
            Models = models;
            foreach (TackModel m in models) _byKey[m.Key] = m;
        }

        public TackModel Find(string key) => _byKey.TryGetValue(key, out TackModel m) ? m : null;

        public static TackFile FromBytes(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes), Encoding.UTF8))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "HHTK") throw new InvalidDataException("not an HHTK file");
                uint version = r.ReadUInt32();
                if (version != 1) throw new InvalidDataException("HHTK version " + version);
                var models = new TackModel[r.ReadUInt32()];
                for (int m = 0; m < models.Length; m++)
                {
                    var model = new TackModel { Key = Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16())), Flags = r.ReadByte() };
                    model.Numbers = new double[r.ReadUInt16()];
                    for (int k = 0; k < model.Numbers.Length; k++) model.Numbers[k] = r.ReadDouble();
                    model.Pieces = new TackPiece[r.ReadUInt16()];
                    for (int p = 0; p < model.Pieces.Length; p++)
                    {
                        var piece = new TackPiece { Part = r.ReadByte(), Kind = r.ReadByte() };
                        piece.Tile = Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
                        piece.Vertices = (int)r.ReadUInt32();
                        int indices = (int)r.ReadUInt32();
                        bool uv = r.ReadByte() != 0;
                        piece.Positions = Floats(r, piece.Vertices * 3);
                        piece.Normals = Floats(r, piece.Vertices * 3);
                        piece.Colours = Floats(r, piece.Vertices * 3);
                        if (uv) piece.Uvs = Floats(r, piece.Vertices * 2);
                        piece.Indices = new int[indices];
                        for (int k = 0; k < indices; k++) piece.Indices[k] = r.ReadUInt16();
                        model.Pieces[p] = piece;
                    }
                    models[m] = model;
                }
                return new TackFile(models);
            }
        }

        private static float[] Floats(BinaryReader r, int count)
        {
            var bytes = r.ReadBytes(count * 4);
            var floats = new float[count];
            Buffer.BlockCopy(bytes, 0, floats, 0, bytes.Length);
            return floats;
        }

        /// <summary>horsemesh.js horseModelKey of a spec (the withers are not in it).</summary>
        public static string KeyOf(string breed, string barding, string style, string coat, int seed, bool caparison, string corner) =>
            breed + "|" + barding + "|" + (string.IsNullOrEmpty(style) ? "-" : style) + "|" + coat + "|" + seed + "|" + (caparison ? "c" : "-") + "|full|" + (string.IsNullOrEmpty(corner) ? "-" : corner) + "|model";
    }
}
