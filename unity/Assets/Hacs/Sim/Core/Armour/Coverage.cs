// src/coverage.js (slice C4a): what of a man his armour covers, read off the armour as it is drawn (ARMOR_KINDS). ARMOUR_COVER, EDGE_TURNS and COVERED_STUFF
// are generated tables (LeafTables.g.cs, t.LeafBody); ARMOR_KINDS is t.LeafBody.ArmorKinds. Every function is the source's, in its order of evaluation.
//
// The shapes of the source's loose objects: a piece is [from, to, inflate, paint] (`CoverPiece` is the result's `{ from, to, material, slot }`); a kit's
// `coverAlso` is `CoverAlso` (slot -> its pieces [from, to, stuff], a skirt's [hem, stuff]); `arms` is `ArmSleeves` (the other kit's upperArm and forearm slot
// values, as the table writes them).
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Armour
{
    /// <summary>`{ from, to, material, slot }`: one piece's stretch of a part (t along it) and what it is made of.</summary>
    public sealed class CoverPiece
    {
        public double From;
        public double To;
        public string Material;
        public string Slot;

        /// <summary>
        /// Where round the part the piece is, for one that does not go all round it (a breastplate without a back, a cuisse strapped behind); null for one that does, as every
        /// piece the table draws without a fifth member.
        /// </summary>
        public PieceReach Reach;

        /// <summary>How thick the plate is, as a share of the plate the kit's own figures are for: its proof goes with this to the <see cref="ThickPower"/>. 1 where the table says nothing.</summary>
        public double Thick => Reach?.Thick ?? 1;

        /// <summary>The energy to go through a sheet goes with its thickness to this power (Wierzbicki, in Williams, "What can scientific analysis tell us": twice the plate, three times the work).</summary>
        public const double ThickPower = 1.6;
    }

    /// <summary>
    /// A table piece's fifth member, `[from, to, inflate, paint, { round, open, thick, yields }]`, which the drawing does not read: what of the part's round it covers and how thick it
    /// is. Unity's own (the web's pieces all go round and are one thickness); a piece without it is as it always was.
    /// </summary>
    public sealed class PieceReach
    {
        /// <summary>
        /// `round`: on the trunk, how many degrees round from straight ahead it goes, either side, up its height: [t, degrees] points, straight between them and level past the ends (a breastplate
        /// to just past the side line, cut in at the arm-holes above); null: all round.
        /// </summary>
        public double[][] Round;

        /// <summary>How far round it goes at <paramref name="along"/> of the part (degrees); 180 for one that goes all round.</summary>
        internal double RoundAt(double along)
        {
            if (Round == null) return 180;
            if (along <= Round[0][0]) return Round[0][1];
            for (int i = 1; i < Round.Length; i++)
                if (along <= Round[i][0]) return Round[i - 1][1] + (Round[i][1] - Round[i - 1][1]) * (along - Round[i - 1][0]) / (Round[i][0] - Round[i - 1][0]);
            return Round[Round.Length - 1][1];
        }

        /// <summary>`open`: on a limb, the side it leaves open, as a gap's `faces` (trunk, inside, crease); null: closed.</summary>
        public string Open;

        /// <summary>`openFrom`: how squarely a surface must face that side to be open (the cosine).</summary>
        public double OpenFrom;

        /// <summary>`thick`: see <see cref="CoverPiece.Thick"/>.</summary>
        public double Thick = 1;

        /// <summary>`yields`: a soft piece hanging over plate (a mail skirt over the cuisses): where plate is there too, the plate is what is met.</summary>
        public bool Yields;

        internal bool Sided => Round != null || Open != null;

        internal static PieceReach Read(DataNode n)
        {
            var reach = new PieceReach();
            foreach (var member in n.Members) // js-for-of
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "round":
                        reach.Round = new double[v.Count][];
                        for (int i = 0; i < v.Count; i++) reach.Round[i] = new[] { v[i][0].Number(), v[i][1].Number() };
                        break;
                    case "open": reach.Open = v.Text(); break;
                    case "openFrom": reach.OpenFrom = v.Number(); break;
                    case "thick": reach.Thick = v.Number(); break;
                    case "yields": reach.Yields = v.Bool(); break;
                    default: throw new FormatException(v.Path + ": a piece's reach has no such key");
                }
            }
            return reach;
        }
    }

    /// <summary>The coverage of an armour kind: a list of pieces per struck part, and the hand and the foot each a material or null.</summary>
    public sealed class ArmourCover
    {
        public readonly List<CoverPiece> Trunk = new List<CoverPiece>();
        public readonly List<CoverPiece> UpperArm = new List<CoverPiece>();
        public readonly List<CoverPiece> Forearm = new List<CoverPiece>();
        public readonly List<CoverPiece> Thigh = new List<CoverPiece>();
        public readonly List<CoverPiece> Shank = new List<CoverPiece>();
        public string Hand;
        public string Foot;

        /// <summary>`cover.quilted`: set by the caller (outfits.js) on a kit whose cloth coat counts as armour; undefined (false) otherwise.</summary>
        public bool Quilted;
    }

    /// <summary>One piece of a kit's `coverAlso`: [from, to, stuff] (a skirt's: [hem, stuff], with <see cref="From"/> the hem and <see cref="To"/> unused).</summary>
    public sealed class AlsoPiece
    {
        public double From;
        public double To;
        public string Stuff;
    }

    /// <summary>A kit's `coverAlso` as an object: each slot (trunk, upperArm, forearm, thigh, skirt, ...) its extra pieces, in the object's order. (The string 'whole' is <see cref="CoverOptions.AlsoWhole"/>.)</summary>
    public sealed class CoverAlso
    {
        public readonly OrderedMap<string, AlsoPiece[]> Slots = new OrderedMap<string, AlsoPiece[]>();
    }

    /// <summary>`arms` of coverageOf (outfits.js armPieceOf `table`): the slot values of the other kit's upperArm and forearm, each as the armour table writes a slot (`{ l, r }`, a piece, a list of pieces) or null.</summary>
    public sealed class ArmSleeves
    {
        public DataNode UpperArm;
        public DataNode Forearm;
    }

    /// <summary>coverageOf's options object: `{ fists, hands, feet, side = 'l', also, arms }`.</summary>
    public sealed class CoverOptions
    {
        public string Fists;
        public string Hands;
        public string Feet;
        public string Side = "l";

        /// <summary>`also === 'whole'`: armour drawn whole by a module of its own (the exoframe's plates).</summary>
        public bool AlsoWhole;

        public CoverAlso Also;
        public ArmSleeves Arms;
    }

    public static class Coverage
    {
        // ---- the source's loose piece, as the table and `coverAlso` write it -------------------------------------------------------------------------

        // One piece as destructured `[from, to, , paint]`: absent members are undefined (null).
        private sealed class RawPiece
        {
            public double? From;
            public double? To;
            public DataNode Paint;
            public string Stuff; // paint = { stuff } (a coverAlso piece)
            public PieceReach Reach;
        }

        // The value of one slot of the kind as the source's `kind[slot]` holds it: a table node, or the list built from coverAlso; Null is the explicit null of `arms`.
        private sealed class SlotValue
        {
            public DataNode Node;
            public List<RawPiece> List;
        }

        private static double? NumberAt(DataNode n, int index) => index < n.Count && n[index].IsNumber ? n[index].Number() : (double?)null;

        private static RawPiece PieceOf(DataNode n) => new RawPiece { From = NumberAt(n, 0), To = NumberAt(n, 1), Paint = n.Count > 3 ? n[3] : null, Reach = n.Count > 4 ? PieceReach.Read(n[4]) : null };


        /// <summary>The pieces of an armour kind's slot, for the left side (`pieces(kind, slot, side)`).</summary>
        private static List<RawPiece> Pieces(DataNode kind, OrderedMap<string, SlotValue> over, string slot, string side)
        {
            DataNode node;
            if (over.TryGetValue(slot, out SlotValue set))
            {
                if (set == null) return new List<RawPiece>();
                if (set.List != null)
                {
                    // An array: its first element an array makes it the list; an empty one is `[[]]`, one piece of nothing.
                    if (set.List.Count == 0) return new List<RawPiece> { new RawPiece() };
                    return set.List;
                }
                node = set.Node;
            }
            else node = Prop(kind, slot);
            if (!ArmourKinds.Truthy(node)) return new List<RawPiece>();
            DataNode forSide;
            if (node.IsArray) forSide = node;
            else if (node.IsObject) forSide = Prop(node, side);
            else forSide = null; // a string or a number has no `.l`
            if (!ArmourKinds.Truthy(forSide)) return new List<RawPiece>();
            if (!forSide.IsArray) throw new FormatException(forSide.Path + " is not a piece or a list of pieces");
            var list = new List<RawPiece>();
            if (forSide.Count > 0 && forSide[0].IsArray)
            {
                for (int i = 0; i < forSide.Count; i++) list.Add(PieceOf(forSide[i]));
            }
            else list.Add(PieceOf(forSide));
            return list;
        }

        private static DataNode Prop(DataNode obj, string key) => obj != null && obj.IsObject && obj.Has(key) ? obj[key] : null;

        /// <summary>What a piece is (pieceMaterial), or 'cloth' for a quilted or cloth one (a surcoat's heraldry is cloth). Iron splints sewn on cloth: armour, though its base is the garment's.</summary>
        private static string MaterialOf(RawPiece piece)
        {
            if (piece.Stuff != null && piece.Stuff.Length != 0) return piece.Stuff;
            DataNode paint = piece.Paint;
            if (paint != null && paint.IsObject)
            {
                DataNode stuff = Prop(paint, "stuff");
                if (ArmourKinds.Truthy(stuff)) return stuff.Text();
                if (ArmourKinds.Truthy(Prop(paint, "splints"))) return "splint";
                if (ArmourKinds.Truthy(Prop(paint, "lames"))) return "steel";
            }
            return ArmourKinds.PieceMaterial(paint) ?? "cloth";
        }

        // ---- the harness drawn whole elsewhere ------------------------------------------------------------------------------------------------------

        // `whole(material)({ fists, feet })`: steel (or pad) over every part; the hand under a gauntlet, the foot under sabatons or steel.
        private static ArmourCover Whole(Tables t, string material, string fists, string feet)
        {
            ArmourCoverTable cover = t.LeafBody.ArmourCover;
            var result = new ArmourCover();
            result.Trunk.Add(new CoverPiece { From = 0, To = 1, Material = material, Slot = "trunk" });
            result.UpperArm.Add(new CoverPiece { From = 0, To = 1, Material = material, Slot = "upperArm" });
            result.Forearm.Add(new CoverPiece { From = 0, To = cover.HandFrom, Material = material, Slot = "forearm" });
            result.Thigh.Add(new CoverPiece { From = 0, To = 1, Material = material, Slot = "thigh" });
            result.Shank.Add(new CoverPiece { From = 0, To = cover.FootFrom, Material = material, Slot = "shin" });
            result.Hand = fists == "gauntlet" ? material : null;
            result.Foot = feet == "sabaton" || material == "steel" ? material : null;
            return result;
        }

        /// <summary>Whether coverage is known for an armour kind (drawn from the table, or whole): else a kit keeps its figures everywhere.</summary>
        public static bool CoverageKnown(Tables t, string armorKind, CoverAlso also = null, ArmSleeves arms = null, bool alsoWhole = false) =>
            alsoWhole || also != null || arms != null || armorKind == "plate" || t.LeafBody.ArmorKinds.Kind(armorKind) != null;

        /// <summary>
        /// The coverage of an armour kind (`armorKind`, a key of ARMOR_KINDS) on each struck part (trunk, upperArm, forearm, thigh, shank, and the hand and the foot).
        /// `options.Fists`, `Hands`, `Feet`: the kit's (outfits.js), for the hand and the foot.
        /// </summary>
        public static ArmourCover CoverageOf(Tables t, string armorKind, CoverOptions options = null)
        {
            options = options ?? new CoverOptions();
            ArmourCoverTable armour = t.LeafBody.ArmourCover;
            string fists = options.Fists, hands = options.Hands, feet = options.Feet, side = options.Side;
            // A harness drawn whole elsewhere (wardrobe.js: the knight's plate, cap-a-pie): steel over every part. A kit whose armour is
            // drawn whole by a module of its own (`also: 'whole'`: the exoframe's plates, exoview.js) likewise, in its own stuff.
            if (options.AlsoWhole) return Whole(t, "pad", fists, feet);
            if (armorKind == "plate") return Whole(t, "steel", fists, feet);
            DataNode kind = t.LeafBody.ArmorKinds.Kind(armorKind) ?? null;
            var over = new OrderedMap<string, SlotValue>();
            // Armour that is there but not drawn by the table (a kit's `coverAlso`): hidden under a robe (Guan Yu's scale), or drawn by a module of its own
            // (the o-yoroi's box, oyoroi.js). Each slot's pieces [from, to, stuff] (a skirt's [hem, stuff]), added to what is drawn.
            if (options.Also != null)
            {
                foreach (var entry in options.Also.Slots) // js-for-of
                {
                    string slot = entry.Key;
                    List<RawPiece> own = Pieces(kind, over, slot, side);
                    var list = new List<RawPiece>(own);
                    AlsoPiece[] extra = entry.Value;
                    for (int i = 0; i < extra.Length; i++)
                    {
                        AlsoPiece piece = extra[i];
                        list.Add(slot == "skirt"
                            ? new RawPiece { From = piece.From, To = 0, Stuff = piece.Stuff }
                            : new RawPiece { From = piece.From, To = piece.To, Stuff = piece.Stuff });
                    }
                    over[slot] = new SlotValue { List = list };
                }
            }
            // An arm piece of another kit worn in the arm slot (`arms`, outfits.js armPieceOf) in place of the kit's own sleeves of armour: the trunk's pieces
            // stay, the arms' are the piece's.
            if (options.Arms != null)
            {
                over["upperArm"] = options.Arms.UpperArm == null || options.Arms.UpperArm.IsNull ? null : new SlotValue { Node = options.Arms.UpperArm };
                over["forearm"] = options.Arms.Forearm == null || options.Arms.Forearm.IsNull ? null : new SlotValue { Node = options.Arms.Forearm };
            }
            var cover = new ArmourCover();
            AddPart(cover.Trunk, "trunk", "trunk", kind, over, side, armour);
            AddPart(cover.UpperArm, "upperArm", "upperArm", kind, over, side, armour);
            AddPart(cover.Forearm, "forearm", "forearm", kind, over, side, armour);
            AddPart(cover.Thigh, "thigh", "thigh", kind, over, side, armour);
            AddPart(cover.Shank, "shank", "shin", kind, over, side, armour);
            // Knee cops: from `from` to `to` down the thigh (0 the hip, 1 the knee), on past the knee onto the shank.
            List<RawPiece> knees = Pieces(kind, over, "knee", side);
            for (int i = 0; i < knees.Count; i++)
            {
                double from = knees[i].From ?? double.NaN, to = knees[i].To ?? double.NaN;
                string material = MaterialOf(knees[i]);
                cover.Thigh.Add(new CoverPiece { From = Js.Max(0, from), To = Js.Min(1, to), Material = material, Slot = "knee", Reach = knees[i].Reach });
                if (to > 1) cover.Shank.Add(new CoverPiece { From = 0, To = Js.Min(1, to - 1), Material = material, Slot = "knee", Reach = knees[i].Reach });
            }
            // The skirt: from the hip to its hem down the thigh, and on down the shank past the knee.
            List<RawPiece> skirt = Pieces(kind, over, "skirt", side);
            for (int i = 0; i < skirt.Count; i++)
            {
                double hem = skirt[i].From ?? double.NaN;
                string material = MaterialOf(skirt[i]);
                cover.Thigh.Add(new CoverPiece { From = 0, To = Js.Min(1, hem), Material = material, Slot = "skirt", Reach = skirt[i].Reach });
                if (hem > 1) cover.Shank.Add(new CoverPiece { From = 0, To = Js.Min(1, (hem - 1) * armour.ThighOverShank), Material = material, Slot = "skirt", Reach = skirt[i].Reach });
            }
            if (fists == "gauntlet") cover.Hand = "steel";
            else if (hands == "tekko") cover.Hand = "tekko";
            if (feet == "sabaton") cover.Foot = "steel";
            return cover;
        }

        private static void AddPart(List<CoverPiece> into, string part, string slot, DataNode kind, OrderedMap<string, SlotValue> over, string side, ArmourCoverTable armour)
        {
            List<RawPiece> pieces = Pieces(kind, over, slot, side);
            for (int i = 0; i < pieces.Count; i++)
            {
                double from = pieces[i].From ?? double.NaN, to = pieces[i].To ?? double.NaN;
                // (A forearm's `to` at or below 0 counts back from the wrist, ~0.98 of the way to the fist: loftbody.js.)
                double end = part == "forearm" && to <= 0 ? 0.98 + to : to;
                into.Add(new CoverPiece { From = Js.Max(0, from), To = Js.Min(part == "forearm" ? armour.HandFrom : 1, end), Material = MaterialOf(pieces[i]), Slot = slot, Reach = pieces[i].Reach });
            }
        }

        // `cover?.[part] ?? []`, for the parts that are lists; the hand and the foot hold a material or null (a material is not a list: the source's `.filter` would throw).
        private static List<CoverPiece> ListOf(ArmourCover cover, string part)
        {
            if (cover == null) return new List<CoverPiece>();
            switch (part)
            {
                case "trunk": return cover.Trunk;
                case "upperArm": return cover.UpperArm;
                case "forearm": return cover.Forearm;
                case "thigh": return cover.Thigh;
                case "shank": return cover.Shank;
                case "hand": if (cover.Hand != null) throw new InvalidOperationException("cover.hand is a material, not a list of pieces"); return new List<CoverPiece>();
                case "foot": if (cover.Foot != null) throw new InvalidOperationException("cover.foot is a material, not a list of pieces"); return new List<CoverPiece>();
                default: return new List<CoverPiece>();
            }
        }

        /// <summary>The pieces drawn on a part, in the order drawn (the list itself, not to be written): what PiecesAt filters, for a caller that walks it from the last drawn without a list made.</summary>
        public static List<CoverPiece> PieceList(ArmourCover cover, string part) => ListOf(cover, part);

        /// <summary>The pieces over a place `t` along a part, outermost (last drawn) first; empty where nothing is drawn over it.</summary>
        public static List<CoverPiece> PiecesAt(ArmourCover cover, string part, double t)
        {
            List<CoverPiece> list = ListOf(cover, part);
            var found = new List<CoverPiece>();
            for (int i = 0; i < list.Count; i++) if (t >= list[i].From && t <= list[i].To) found.Add(list[i]);
            found.Reverse();
            return found;
        }

        private static bool IsArmour(string[] armour, string material)
        {
            for (int i = 0; i < armour.Length; i++) if (armour[i] == material) return true;
            return false;
        }

        /// <summary>What most of a part is covered by (the outermost armour piece along it, ARMOUR_COVER.armour, or `quilted` its cloth), or null where no armour is drawn on it.</summary>
        public static string MostStuff(Tables t, ArmourCover cover, string part)
        {
            string[] armour = t.LeafBody.ArmourCover.Armour;
            var materials = new List<string>(); // Object.entries order: first seen first (none is an integer-like key)
            var counts = new List<int>();
            const int steps = 40;
            for (int step = 0; step < steps; step += 1)
            {
                // (PiecesAt's filter and reverse, walked from the last drawn.)
                double at = (step + 0.5) / steps;
                List<CoverPiece> drawn = ListOf(cover, part);
                CoverPiece found = null;
                for (int i = drawn.Count - 1; i >= 0 && found == null; i--)
                    if (at >= drawn[i].From && at <= drawn[i].To && (IsArmour(armour, drawn[i].Material) || (cover.Quilted && drawn[i].Material == "cloth"))) found = drawn[i];
                if (found != null)
                {
                    int slot = materials.IndexOf(found.Material);
                    if (slot < 0) { materials.Add(found.Material); counts.Add(1); }
                    else counts[slot] += 1;
                }
            }
            // [most] = entries.sort((a, b) => b[1] - a[1]): stable, so the first of the greatest count.
            int best = -1;
            for (int i = 0; i < materials.Count; i++) if (best < 0 || counts[i] > counts[best]) best = i;
            return best < 0 ? null : materials[best];
        }

        /// <summary>The share of a part (0 to 1) that some piece covers, its armour (ARMOUR_COVER.armour) or any (`any`: cloth too).</summary>
        public static double CoveredShare(Tables t, ArmourCover cover, string part, bool any = false)
        {
            string[] armour = t.LeafBody.ArmourCover.Armour;
            List<CoverPiece> all = ListOf(cover, part);
            var list = new List<CoverPiece>();
            for (int i = 0; i < all.Count; i++) if (any || IsArmour(armour, all[i].Material)) list.Add(all[i]);
            if (list.Count == 0) return 0;
            const int steps = 40;
            int covered = 0;
            for (int step = 0; step < steps; step += 1)
            {
                double at = (step + 0.5) / steps;
                bool some = false;
                for (int i = 0; i < list.Count && !some; i++) some = at >= list[i].From && at <= list[i].To;
                if (some) covered += 1;
            }
            return (double)covered / steps;
        }
    }
}
