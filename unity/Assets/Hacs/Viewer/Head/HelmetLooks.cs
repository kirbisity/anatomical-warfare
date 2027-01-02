using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// The headgear of every look a custom battle dresses its men in (GV-UNITS N1), baked by look, not by man, by Viewer/Editor/Bake~/helmlooks.mjs from the
    /// page's own builders: Resources/hacs-helmlooks.bytes (helmetbake.mjs's format: <see cref="HelmetMeshFile"/>) and Resources/hacs-helmlooks-paint.bytes, which
    /// says how each vertex's albedo follows a colour of the man's dress (a role: his helm's colour, its lace, its plume; his armour's steel; his corner), so one
    /// bake serves every theme and side. A man's keys come from his recorded inputs (<see cref="KeysOf"/>): "look=kind.design" for the helm his outfit draws
    /// (outfits.js outfitOf: his kit's design's head, or `outfit.helm`'s), "prop=accessory@kind.design" for each head prop. Pieces are baked on one man's head
    /// (<see cref="RadiusOf"/>): the viewer scales them to another's. No UnityEngine here.
    /// </summary>
    public sealed class HelmetLooks
    {
        public const string LookPrefix = "look=", PropPrefix = "prop=";
        public const int Version = 1;
        public const byte NoRole = 255;

        public readonly HelmetMeshFile File;
        /// <summary>The colour roles ("head.color", "head.plume", "armor.color", "top.color", "corner" ...).</summary>
        public readonly string[] Roles;
        private readonly Dictionary<string, double> _radius = new Dictionary<string, double>();
        private readonly HashSet<string> _empty = new HashSet<string>();
        /// <summary>Per piece of <see cref="File"/>: the role of a war mask's lacquer (or <see cref="NoRole"/>), each vertex's role, and its albedo at the role's black (A) and white (W).</summary>
        public readonly byte[] TintRole;
        public readonly byte[][] Role;
        public readonly short[][] A, W;

        // (round 23) lazy: each piece's paint read with its arrays, on its first use (HelmetMeshFile.Dress), from the packed paint file inflated again as needed
        private readonly byte[] _paintPacked;
        private byte[] _paintRaw;
        private readonly int[] _paintAt;
        private readonly object _paintGate = new object();
        private int _paintIdle;
        /// <summary>(round 23) Run on each piece of a lazy looks file as it is first read, after its paint, before any reader sees it (HelmetLookDress's finish).</summary>
        public Action<int> OnRead;
        /// <summary>Whether the pieces are read (and dressed) on their first use.</summary>
        public bool Lazy => _paintAt != null;

        private HelmetLooks(HelmetMeshFile file, byte[] paint, bool lazy = false)
        {
            File = file;
            byte[] raw = Inflate(paint);
            lazy &= file.Pieces.Length > 0 && file.Pieces[0].Unread;
            if (raw.Length < 8 || raw[0] != 'H' || raw[1] != 'L' || raw[2] != 'K' || raw[3] != 'P') throw new InvalidDataException("not a helmet looks paint file");
            if (BitConverter.ToUInt16(raw, 4) != Version) throw new InvalidDataException("helmet looks paint file version " + BitConverter.ToUInt16(raw, 4));
            int at = 6;
            Roles = new string[BitConverter.ToUInt16(raw, at)]; at += 2;
            for (int i = 0; i < Roles.Length; i++) Roles[i] = Str(raw, ref at);
            int looks = BitConverter.ToUInt16(raw, at); at += 2;
            for (int i = 0; i < looks; i++) { string key = Str(raw, ref at); _radius[key] = BitConverter.ToDouble(raw, at); at += 8; }
            int empties = BitConverter.ToUInt16(raw, at); at += 2;
            for (int i = 0; i < empties; i++) _empty.Add(Str(raw, ref at));
            int pieces = file.Pieces.Length, made = MadeHeads.Kinds.Length;
            TintRole = new byte[pieces + made];
            Role = new byte[pieces + made][];
            A = new short[pieces + made][];
            W = new short[pieces + made][];
            if (lazy)
            {
                _paintPacked = paint;
                _paintRaw = raw;
                _paintAt = new int[pieces];
            }
            for (int p = 0; p < pieces; p++)
            {
                int n = (int)BitConverter.ToUInt32(raw, at); at += 4;
                if (lazy)
                {
                    if (n != file.Pieces[p].VerticesRead) throw new InvalidDataException("helmet looks paint: piece " + p + " has " + n + " vertices, the meshes " + file.Pieces[p].VerticesRead);
                    TintRole[p] = raw[at++];
                    _paintAt[p] = at;
                    at += n * 13;
                    continue;
                }
                if (n != file.Pieces[p].Vertices) throw new InvalidDataException("helmet looks paint: piece " + p + " has " + n + " vertices, the meshes " + file.Pieces[p].Vertices);
                TintRole[p] = raw[at++];
                Role[p] = new byte[n];
                Buffer.BlockCopy(raw, at, Role[p], 0, n); at += n;
                A[p] = new short[n * 3];
                Buffer.BlockCopy(raw, at, A[p], 0, n * 6); at += n * 6;
                W[p] = new short[n * 3];
                Buffer.BlockCopy(raw, at, W[p], 0, n * 6); at += n * 6;
            }
            // (the head gear made in code, after the bake's: painted wholly in the head's colour, each point its shade of it)
            byte colour = (byte)Array.IndexOf(Roles, "head.color");
            foreach (string kind in MadeHeads.Kinds)
            {
                HelmetPiece piece = MadeHeads.Piece(kind, out double[] shade);
                int p = file.Add(piece);
                TintRole[p] = NoRole;
                Role[p] = new byte[shade.Length];
                A[p] = new short[shade.Length * 3];
                W[p] = new short[shade.Length * 3];
                for (int v = 0; v < shade.Length; v++)
                {
                    Role[p][v] = colour;
                    W[p][v * 3] = W[p][v * 3 + 1] = W[p][v * 3 + 2] = (short)Math.Round(255 * shade[v]);
                }
                _radius[LookPrefix + MadeHeads.Prefix + kind] = MadeHeads.Radius;
            }
        }

        public static HelmetLooks FromBytes(byte[] meshes, byte[] paint, bool keepRaw = true) => new HelmetLooks(HelmetMeshFile.FromBytes(meshes, keepRaw), paint);

        /// <summary>
        /// (round 23, the Mono heap) The looks with each piece read on its first use: its arrays, its paint, then <see cref="OnRead"/> (the finish); a battle
        /// holds the pieces its men wear, not every look's (the whole file's pieces are some 70 MB of managed arrays).
        /// </summary>
        /// <param name="meshesAgain">Where the meshes' file can be read again (null: its packed bytes kept): given, a settled file holds none of them.</param>
        public static HelmetLooks Lazily(byte[] meshes, byte[] paint, Func<byte[]> meshesAgain = null)
        {
            var looks = new HelmetLooks(HelmetMeshFile.FromBytes(meshes, keepRaw: false, lazy: true), paint, lazy: true);
            if (looks.Lazy) { looks.File.Dress = looks.ReadPaint; looks.File.PackedAgain = meshesAgain; }
            return looks;
        }

        /// <summary>A piece's paint, as it is read (the piece locked by its reader).</summary>
        private void ReadPaint(HelmetPiece piece)
        {
            int p = piece.Index, n = piece.VerticesRead;
            lock (_paintGate)
            {
                _paintRaw ??= Inflate(_paintPacked);
                int at = _paintAt[p];
                var role = new byte[n];
                Buffer.BlockCopy(_paintRaw, at, role, 0, n); at += n;
                var a = new short[n * 3];
                Buffer.BlockCopy(_paintRaw, at, a, 0, n * 6); at += n * 6;
                var w = new short[n * 3];
                Buffer.BlockCopy(_paintRaw, at, w, 0, n * 6);
                Role[p] = role; A[p] = a; W[p] = w;
                _paintIdle = 0;
            }
            OnRead?.Invoke(p);
        }

        /// <summary>A frame gone by: the inflated files (meshes and paint) let go once no piece has been read for <paramref name="frames"/> frames.</summary>
        public void SettleIfIdle(int frames = 120)
        {
            File.SettleIfIdle(frames);
            if (_paintRaw == null || !Lazy) return;
            if (++_paintIdle > frames) lock (_paintGate) { _paintRaw = null; _paintIdle = 0; }
        }

        /// <summary>Let go of the inflated files now (a battle's pieces read at its open); read again if a piece is asked for later.</summary>
        public void Settle()
        {
            File.Settle();
            if (Lazy) lock (_paintGate) { _paintRaw = null; _paintIdle = 0; }
        }

        /// <summary>Read (and dress) the pieces given now, on worker threads: what a battle's men wear, before its first frame asks for them.</summary>
        public void Warm(IEnumerable<int> pieces) => WarmAhead(pieces).GetAwaiter().GetResult();

        /// <summary>The same, begun: done when the task is.</summary>
        public System.Threading.Tasks.Task WarmAhead(IEnumerable<int> pieces)
        {
            var unread = new List<int>();
            foreach (int p in pieces) if (File.Pieces[p].Unread) unread.Add(p);
            if (unread.Count == 0) return System.Threading.Tasks.Task.CompletedTask;
            File.Unsettle();
            return System.Threading.Tasks.Task.Run(() => System.Threading.Tasks.Parallel.ForEach(unread, ViewerWorkers.Parallel, p => File.Pieces[p].Read()));
        }

        /// <summary>The looks baked (each has pieces), in the file's order.</summary>
        public IEnumerable<string> Keys => _radius.Keys;
        public bool Has(string key) => _radius.ContainsKey(key);
        /// <summary>A look the builders draw nothing for (a crest on a helmet that takes none): known, with no pieces.</summary>
        public bool Empty(string key) => _empty.Contains(key);
        /// <summary>The head radius of the man the look was baked on (0: not baked).</summary>
        public double RadiusOf(string key) => _radius.TryGetValue(key, out double r) ? r : 0;

        // ---- a man's looks ------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The look keys of a man (his helm's first, then each head prop's, in his accessories' order), from his recorded inputs as the bake makes them
        /// (helmlooks.mjs headSource): none for a bare head (`outfit.bareHead`, or a kit's `optionalHead` he has not put on). Empty where the Sim's tables are not there.
        /// </summary>
        public static List<string> KeysOf(DressInputs dress, Tables t, MemoTables memo)
        {
            var keys = new List<string>();
            if (dress == null || t == null) return keys;
            OutfitWorn worn = Outfits.OutfitOf(t, memo, new DressOutfitInputs(dress));
            string source = HeadSource(dress, t, worn);
            if (source != null) keys.Add(LookPrefix + source);
            string optional = t.Outfits.Outfits[worn.Kind]?.OptionalHead;
            DressValue accessories = dress.Accessories;
            for (int i = 0; i < accessories.Count; i++)
            {
                if (!accessories[i].IsString || accessories[i].Text == optional) continue;
                keys.Add(PropPrefix + accessories[i].Text + "@" + (source ?? "none"));
            }
            return keys;
        }

        /// <summary>"kind.design" of the outfit whose design's head the man wears, or null (helmlooks.mjs headSource; outfits.js outfitOf, wornHelm; wardrobe.js dressFor's optionalHead).</summary>
        public static string HeadSource(DressInputs dress, Tables t, OutfitWorn worn)
        {
            if (dress.BareHead) return null;
            string kind = worn.Kind;
            OutfitSpec spec = t.Outfits.Outfits[kind];
            if (spec == null) return null;
            if (spec.OptionalHead != null && !dress.HasAccessory(spec.OptionalHead)) return null;
            string srcKind = kind;
            double srcDesign = KitShelf.HeadDesignOf(dress);
            DressValue helm = dress.Helm;
            string helmKind = helm.Get("kind").AsString(null);
            if (helmKind != null && t.Outfits.Outfits.ContainsKey(helmKind))
            {
                OutfitDesign[] hd = t.Outfits.Outfits[helmKind].Designs;
                double at = Math.Max(0, Math.Min(hd.Length - 1, helm.Get("design").AsNumber(0)));
                if (JsObj.At(hd, at)?.Head != null) { srcKind = helmKind; srcDesign = helm.Get("design").AsNumber(0); }
            }
            OutfitDesign[] designs = t.Outfits.Outfits[srcKind].Designs;
            double design = Math.Max(0, Math.Min(designs.Length - 1, srcDesign));
            OutfitDesign d = JsObj.At(designs, design);
            if (d?.Head == null) return null;
            if (MadeHeads.Has(d.Head.Kind)) return MadeHeads.Prefix + d.Head.Kind;
            string key = srcKind + "." + design.ToString(CultureInfo.InvariantCulture);
            return BakedAs.TryGetValue(key, out string baked) ? baked : key;
        }

        /// <summary>
        /// Designs made since the bake whose helm it has under another design of the kit (its colours are each man's own, by role): the hounskull bascinets of the late 14th-century knight
        /// (as the pointed one of knight/4) and of the white harness of 1415 (as knight/1's).
        /// </summary>
        private static readonly Dictionary<string, string> BakedAs = new Dictionary<string, string> { ["knight.8"] = "knight.4", ["knight.9"] = "knight.4", ["knight.10"] = "knight.1",
            // (12-23, the owner's rule: the frontier horse wears the elite's spire helm; its own bakes are the old steppe helmet, and its fourth design has none)
            ["mingIronLamellar.0"] = "mingElite.0", ["mingIronLamellar.1"] = "mingElite.0", ["mingIronLamellar.2"] = "mingElite.0", ["mingIronLamellar.3"] = "mingElite.0",
            // (kit 1652: the pikeman's pot, the morion and the cabasset as the Spaniard's and the Dutch pikeman's)
            ["scotsGarrison.4"] = "conquistadorPlate.0", ["scotsBuff.1"] = "conquistadorPlate.2", ["scotsPike.0"] = "conquistadorPlate.3", ["scotsPike.1"] = "conquistadorPlate.3",
            ["scotsPike.2"] = "conquistadorPlate.0", ["scotsHarness.0"] = "conquistadorPlate.3",
            // (12-25, the owner's tiers: the Green Standard in the iron douli, and the Ming elite foot (every ordinary soldier's hat is the brimmed one), the garrison in a cloth wrap; what they wear is their kits', this is what lies on the ground)
            ["greenStandard.5"] = "mingBrigandine.0", ["greenStandard.6"] = "mingBrigandine.0", ["greenStandard.7"] = "mingBrigandine.0", ["greenStandard.8"] = "mingBrigandine.0", ["mingEliteInfantry.0"] = "mingBrigandine.0", ["mingEliteInfantry.1"] = "mingBrigandine.0", ["mingEliteInfantry.2"] = "mingBrigandine.0", ["mingEliteInfantry.3"] = "mingBrigandine.0", ["mingGarrison.0"] = "cantonVillager.2", ["mingGarrison.1"] = "cantonVillager.2", ["mingGarrison.2"] = "cantonVillager.2", ["mingGarrison.3"] = "cantonVillager.2", ["mingGarrison.4"] = "cantonVillager.2",
            // (12-25: the ashigaru without a hat, his headband the raider's)
            ["ashigaru.5"] = "wokou.0", ["ashigaru.6"] = "wokou.0" };

        /// <summary>
        /// The man's colour for each role (0xRRGGBB; -1: his dress has none there, and the baked albedo stands): his helm as dressFor makes it (the look's head,
        /// with his side's tint on its colour and lace), his armour's colour (the steel the helm is made of: roleColors steel) and gilt, his top's colour, his corner.
        /// </summary>
        public int[] ColoursOf(DressInputs dress, Tables t, MemoTables memo, int cornerHex)
        {
            var colours = new int[Roles.Length];
            for (int i = 0; i < colours.Length; i++) colours[i] = -1;
            if (dress == null || t == null) return colours;
            OutfitWorn worn = Outfits.OutfitOf(t, memo, new DressOutfitInputs(dress));
            DressValue look = worn.Look == null ? DressValue.Null : DressJson.Of(worn.Look);
            DressValue dressV = HandsFeetDress.DressFor(dress, look);
            DressValue head = look.Get("head");
            DressValue tint = dress.Tint;
            // dressFor :81: `look.head && tint?.armor ? { ...look.head, color: tint.armor, lace: tint.lace ?? look.head.lace } : look.head`
            if (head.IsObject && tint.IsObject && !tint.Get("armor").IsNull)
            {
                head = DressJson.With(head, "color", tint.Get("armor"));
                head = DressJson.With(head, "lace", tint.Get("lace").IsNull ? head.Get("lace") : tint.Get("lace"));
            }
            DressValue armor = dressV.Get("armor"), top = dressV.Get("top");
            for (int i = 0; i < Roles.Length; i++)
            {
                string role = Roles[i];
                DressValue v = DressValue.Null;
                if (role.StartsWith("head.", StringComparison.Ordinal)) v = head.Find(role.Substring(5));
                else if (role == "armor.color") v = armor.Get("color");
                else if (role == "armor.gold") v = armor.Get("gold");
                else if (role == "top.color") v = top.Get("color");
                else if (role == "corner") { colours[i] = cornerHex; continue; }
                colours[i] = HexOf(v, cornerHex);
            }
            return colours;
        }

        /// <summary>A colour value of the dress as 0xRRGGBB ('corner': the corner's; a number as it is; CSS text as three.js reads it), -1 for none.</summary>
        public static int HexOf(DressValue v, int cornerHex)
        {
            if (v.IsNumber) return (int)v.Number & 0xffffff;
            if (!v.IsString || v.Text.Length == 0) return -1;
            if (v.Text == "corner") return cornerHex;
            try { return new R128Color().SetStyle(v.Text).GetHex(); }
            catch (Exception) { return -1; }
        }

        /// <summary>A text naming a set of role colours (for a cache of meshes painted in them).</summary>
        public static string PaintKey(int[] colours)
        {
            var s = new StringBuilder(colours.Length * 7);
            for (int i = 0; i < colours.Length; i++) s.Append(colours[i] < 0 ? "-" : colours[i].ToString("x6", CultureInfo.InvariantCulture)).Append(',');
            return s.ToString();
        }

        /// <summary>Whether piece <paramref name="index"/> takes any colour from a role (else every man wears it as baked).</summary>
        public bool Painted(int index)
        {
            if (TintRole[index] != NoRole) return true;
            File.Pieces[index].Read();
            byte[] roles = Role[index];
            for (int v = 0; v < roles.Length; v++) if (roles[v] != NoRole) return true;
            return false;
        }

        /// <summary>Piece <paramref name="index"/> in these role colours: a copy whose albedo (and a war mask's lacquer) follow them; the geometry is shared.</summary>
        public HelmetPiece Paint(int index, int[] colours)
        {
            HelmetPiece p = File.Pieces[index];
            p.Read();
            var rgba = (byte[])p.Rgba.Clone();
            byte[] roles = Role[index];
            short[] a = A[index], w = W[index];
            for (int v = 0; v < roles.Length; v++)
            {
                int role = roles[v];
                if (role == NoRole || colours[role] < 0) continue;
                int c = colours[role];
                for (int k = 0; k < 3; k++)
                {
                    int channel = (c >> (16 - 8 * k)) & 255;
                    double value = a[v * 3 + k] + (w[v * 3 + k] - a[v * 3 + k]) * channel / 255.0;
                    rgba[v * 4 + k] = (byte)Math.Max(0, Math.Min(255, Math.Round(value)));
                }
            }
            uint tint = p.MaskTint;
            if (TintRole[index] != NoRole && colours[TintRole[index]] >= 0) tint = (uint)colours[TintRole[index]];
            return new HelmetPiece
            {
                Key = p.Key, Group = p.Group, Sheet = p.Sheet, Anchor = p.Anchor, Mode = p.Mode, Relief = p.Relief, Flags = p.Flags, MaskTint = tint,
                FitKind = p.FitKind, Origin = p.Origin, Span = p.Span, MaskPoint = p.MaskPoint, MaskAxis = p.MaskAxis, Breadth = p.Breadth, Exact = p.Exact,
                Vertices = p.Vertices, Positions = p.Positions, Normals = p.Normals, Uv = p.Uv, Rgba = rgba, Rough = p.Rough, Metal = p.Metal, Indices = p.Indices,
                BodyAt = p.BodyAt, BodyLength = p.BodyLength,
            };
        }

        private static byte[] Inflate(byte[] file)
        {
            if (file.Length < 2 || file[0] != 0x1f || file[1] != 0x8b) return file;
            using var input = new MemoryStream(file);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            return output.ToArray();
        }

        private static string Str(byte[] raw, ref int at)
        {
            int n = raw[at++];
            string text = Encoding.UTF8.GetString(raw, at, n);
            at += n;
            return text;
        }
    }
}
