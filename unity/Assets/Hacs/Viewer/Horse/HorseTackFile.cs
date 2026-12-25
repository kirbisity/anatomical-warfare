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
        /// <summary>A template's (HHTK v2): each vertex's hair, 0 none, 1 the coat's mane colour, 2 0.8 of it; null where the piece has no hair.</summary>
        public byte[] Hair;
        /// <summary>A template's (HHTK v2): the vertices the blue corner's cloth recolours, and their colours (r, g, b each); empty where none.</summary>
        public int[] BlueVertices = Array.Empty<int>();
        public float[] BlueColours = Array.Empty<float>();
        /// <summary>A piece that goes with more than its part (<see cref="HorseTrapper"/>): two of the horse's own bones a vertex and their weights; null: the part's.</summary>
        public int[] Bones;
        public float[] Weights;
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
        /// <summary>A seedless template (Bake~/horsetack-roster.mjs): its hair and corner are put in by <see cref="TackFile.Derive"/>.</summary>
        public bool Template => (Flags & 8) != 0;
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
            using (LoadLap.Time("prepare: tack file read")) return Read(bytes);
        }

        private static TackFile Read(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes), Encoding.UTF8))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "HHTK") throw new InvalidDataException("not an HHTK file");
                uint version = r.ReadUInt32();
                if (version != 1 && version != 2) throw new InvalidDataException("HHTK version " + version);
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
                        if (version >= 2)
                        {
                            if (r.ReadByte() != 0) piece.Hair = r.ReadBytes(piece.Vertices);
                            int blues = (int)r.ReadUInt32();
                            piece.BlueVertices = new int[blues];
                            piece.BlueColours = new float[blues * 3];
                            for (int b = 0; b < blues; b++)
                            {
                                piece.BlueVertices[b] = r.ReadUInt16();
                                for (int c = 0; c < 3; c++) piece.BlueColours[b * 3 + c] = r.ReadSingle();
                            }
                        }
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

        /// <summary>A template's key (Bake~/horsetack-roster.mjs seedlessKey): the look without the seed, the coat or the corner.</summary>
        public static string SeedlessKeyOf(string breed, string barding, string style, bool caparison) =>
            breed + "|" + barding + "|" + (string.IsNullOrEmpty(style) ? "-" : style) + "|" + (caparison ? "c" : "-") + "|seedless";

        /// <summary>
        /// A template made one horse's model, as horsemesh.js buildHorseModel makes it of the horse's coat, seed and corner: the hair's vertices (the forelock,
        /// the ridge) in horseCoat(coat, seed).mane, the blue cloth where the corner is blue (horsemesh.js `dyed`), the mane's side and tufts drawn from
        /// horseRandom(seed * 31 + 7) (length, width, phase a tuft, in the page's order) and the mane's and tail's colour. The geometry is the template's own
        /// (shared); the bake checked it is the same for every coat and seed.
        /// </summary>
        public static TackModel Derive(TackModel template, string key, int coatRgb, int seed, string corner)
        {
            HorseCoat coat = HorseCoats.Coat(coatRgb, seed);
            double[] mane = coat.Mane;
            var numbers = (double[])template.Numbers.Clone();
            double w = numbers[0];
            var random = new HorseCoats.Random((uint)(seed * 31 + 7));
            numbers[25] = random.Next() < 0.5 ? 1 : -1;
            int tufts = (int)numbers[33];
            for (int k = 0; k < tufts; k++)
            {
                int at = 34 + k * 8;
                double length = numbers[at + 5];
                numbers[at + 5] = (0.75 + 0.55 * random.Next()) * length * (k == 0 ? 0.6 : 1) * w;
                numbers[at + 6] = (0.075 + 0.025 * random.Next()) * w;
                numbers[at + 7] = k * 0.7 + random.Next();
            }
            for (int c = 0; c < 3; c++) { numbers[27 + c] = mane[c]; numbers[30 + c] = mane[c]; }
            bool blue = corner == "blue";
            var pieces = new TackPiece[template.Pieces.Length];
            for (int p = 0; p < pieces.Length; p++)
            {
                TackPiece t = template.Pieces[p];
                bool recolour = t.Hair != null || (blue && t.BlueVertices.Length > 0);
                float[] colours = t.Colours;
                if (recolour)
                {
                    colours = (float[])t.Colours.Clone();
                    if (t.Hair != null)
                        for (int v = 0; v < t.Vertices; v++)
                            if (t.Hair[v] != 0)
                                for (int c = 0; c < 3; c++) colours[v * 3 + c] = (float)(t.Hair[v] == 1 ? mane[c] : mane[c] * 0.8);
                    if (blue)
                        for (int b = 0; b < t.BlueVertices.Length; b++)
                            for (int c = 0; c < 3; c++) colours[t.BlueVertices[b] * 3 + c] = t.BlueColours[b * 3 + c];
                }
                pieces[p] = new TackPiece { Part = t.Part, Kind = t.Kind, Tile = t.Tile, Vertices = t.Vertices, Positions = t.Positions, Normals = t.Normals, Colours = colours, Uvs = t.Uvs, Indices = t.Indices };
            }
            return new TackModel { Key = key, Flags = template.Flags & ~8, Numbers = numbers, Pieces = pieces };
        }

        /// <summary>A horse's model with another's head pieces (its bridle, forelock and chanfron) in place of its own: two of one breed, whose heads are alike.</summary>
        public static TackModel WithHeadOf(TackModel model, TackModel other)
        {
            var pieces = new List<TackPiece>();
            foreach (TackPiece p in model.Pieces) if (p.Part != Head) pieces.Add(p);
            foreach (TackPiece p in other.Pieces) if (p.Part == Head) pieces.Add(p);
            return new TackModel { Key = model.Key, Flags = model.Flags, Numbers = model.Numbers, Pieces = pieces.ToArray() };
        }

        /// <summary>A horse's model with the bake's trapper, if it has one, given place to the cloth made on the drawn horse (<see cref="HorseTrapper"/>).</summary>
        public static TackModel WithTrapper(TackModel model)
        {
            int at = Array.FindIndex(model.Pieces, p => p.Tile == HorseTrapper.Tile);
            if (at < 0) return model;
            var pieces = (TackPiece[])model.Pieces.Clone();
            pieces[at] = HorseTrapper.Of(model.Withers);
            for (int p = 0; p < pieces.Length; p++) if (p != at && pieces[p].Part == Body) pieces[p] = HorseTrapper.Over(pieces[p], model.Withers);
            return new TackModel { Key = model.Key, Flags = model.Flags, Numbers = model.Numbers, Pieces = pieces };
        }

        /// <summary>horsemesh.js horseModelKey of a spec (the withers are not in it).</summary>
        public static string KeyOf(string breed, string barding, string style, string coat, int seed, bool caparison, string corner) =>
            breed + "|" + barding + "|" + (string.IsNullOrEmpty(style) ? "-" : style) + "|" + coat + "|" + seed + "|" + (caparison ? "c" : "-") + "|full|" + (string.IsNullOrEmpty(corner) ? "-" : corner) + "|model";
    }
}
