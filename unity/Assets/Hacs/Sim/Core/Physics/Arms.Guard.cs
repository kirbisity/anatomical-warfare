// Slice C7.1 part 3: what a man's kit stops where it is struck (src/physics.js protectionAt :969, wholeStuffAt :987, stuffAt :997, armourPieceAt
// :1016, guardAt :1026, kitGuardAt :1036, wornProtection :1086, uncovered :1095, armourCoverOf :1103), over coverage.js (C4a's Coverage).
//
// protectionAt's result is a spread of the kit's own records (`{ ...gear.protection, deflects, bites: undefined, ...own }`): GuardOver keeps
// its keys in the source's Object.keys order with their values (a number, a flag, a stuff, the kit's `bullet` and `regions` records; null
// where a key holds undefined), so a reader sees what the source's object holds and a golden its keys. armourCoverOf's cache (the source's
// non-enumerable `gear.coverCache`) is a non-public field of GearTraits (Engine/GearTraits.Cover.cs): not a key of any record.
using System.Collections.Generic;
using Hacs.Sim.Armour;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>protectionAt's result (physics.js:969): the guard over a place on him, its keys in the source's order.</summary>
    public sealed class GuardOver
    {
        private readonly List<string> _keys = new List<string>(10);
        private readonly List<object> _values = new List<object>(10);

        public int Count => _keys.Count;

        public string KeyAt(int index) => _keys[index];

        /// <summary>The value at <paramref name="index"/>: a double, a bool, a string, a table record; null where the key holds undefined.</summary>
        public object ValueAt(int index) => _values[index];

        public bool Has(string key) => _keys.IndexOf(key) >= 0;

        /// <summary>`guard[key]`: null where absent or undefined.</summary>
        public object Get(string key)
        {
            int at = _keys.IndexOf(key);
            return at < 0 ? null : _values[at];
        }

        public double? Number(string key) => Get(key) is double value ? value : (double?)null;

        public double? Blunt => Number("blunt");
        public double? Cut => Number("cut");
        public double? Pierce => Number("pierce");
        public double? Bites => Number("bites");
        public bool? Deflects => Get("deflects") is bool value ? value : (bool?)null;
        public bool? Worn => Get("worn") is bool value ? value : (bool?)null;
        public string Stuff => Get("stuff") as string;
        public OutfitProtectionBullet Bullet => Get("bullet") as OutfitProtectionBullet;
        public TableMap<OutfitGuard> Regions => Get("regions") as TableMap<OutfitGuard>;

        /// <summary>`o.key = value` on the object being built (a new key goes last).</summary>
        internal GuardOver Set(string key, object value)
        {
            int at = _keys.IndexOf(key);
            if (at < 0)
            {
                _keys.Add(key);
                _values.Add(value);
            }
            else _values[at] = value;
            return this;
        }

        /// <summary>`...record`: a table record's own keys in its order (undefined ones as undefined); nothing for none.</summary>
        internal GuardOver Spread(TableRecord record)
        {
            if (record == null) return this;
            for (int i = 0; i < record.Keys.Count; i++)
            {
                string key = record.Keys[i];
                Set(key, record.IsUndefined(key) ? null : record.Get(key));
            }
            return this;
        }

        /// <summary>`...entry`: a generated table object's keys (COVERED_STUFF's entries: numbers).</summary>
        internal GuardOver Spread(TableObject entry)
        {
            if (entry == null) return this;
            string[] keys = entry.Keys();
            for (int i = 0; i < keys.Length; i++)
            {
                object value = entry.Num(keys[i]);
                if (value == null) value = entry.Bool(keys[i]);
                if (value == null) value = entry.Str(keys[i]);
                Set(keys[i], value);
            }
            return this;
        }

        internal GuardOver Spread(GuardOver other)
        {
            for (int i = 0; i < other._keys.Count; i++) Set(other._keys[i], other._values[i]);
            return this;
        }

        internal static GuardOver Of(TableRecord record) => new GuardOver().Spread(record);

        internal GuardOver Copy() => new GuardOver().Spread(this);
    }

    /// <summary>The surface a blow or a missile met on a man, by the way it faces: which pieces of his armour that go only part of the way round a part are there.</summary>
    public sealed class StruckSide
    {
        private readonly Tables _t;
        private readonly Fighter _fighter;
        private readonly string _key;
        private readonly double[] _normal;

        public StruckSide(Tables t, Fighter fighter, string key, double[] normal) { _t = t; _fighter = fighter; _key = key; _normal = normal; }

        internal bool Within(PieceReach reach, double along)
        {
            if (reach.Round != null && Gaps.RoundOf(_t, _fighter, _normal) > reach.RoundAt(along)) return false;
            return reach.Open == null || Gaps.TowardOpening(_t, _fighter, _key, reach.Open, _normal) < reach.OpenFrom;
        }
    }

    public static partial class Arms
    {
        /// <summary>A kit's coverage on one side (coverage.js coverageOf), with what armourCoverOf adds: `main`, the kit's own stuff.</summary>
        internal sealed class SideCover
        {
            public ArmourCover Cover;
            public string Main;
        }

        /// <summary>armourCoverOf's `{ l, r }`, or none where coverage is not known.</summary>
        internal sealed class KitCover
        {
            public SideCover L;
            public SideCover R;
        }

        /// <summary>The parts armourCoverOf reads for armour stuff to call a kit more than quilted (physics.js:1112): a new array, no static state.</summary>
        private static string[] CoverParts() => new[] { "trunk", "upperArm", "forearm", "thigh", "shank" };

        /// <summary>`capsuleKey.replace(/^[lr](?=[A-Z])/, '')`.</summary>
        private static string PartOf(string key) => Sided(key) ? key.Substring(1) : key;

        /// <summary>`/^[lr](?=[A-Z])/.test(capsuleKey)`.</summary>
        private static bool Sided(string key) => key.Length > 1 && (key[0] == 'l' || key[0] == 'r') && key[1] >= 'A' && key[1] <= 'Z';

        /// <summary>The side a key names (`capsuleKey[0]`), else 'l'.</summary>
        private static string SideOfKey(string key) => Sided(key) ? key.Substring(0, 1) : "l";

        /// <summary>`part === 'trunk' ? 'trunk' : part[0].toLowerCase() + part.slice(1)`.</summary>
        private static string NameOf(string part) => part == "trunk" ? "trunk" : part.Length == 0 ? part : char.ToLowerInvariant(part[0]) + part.Substring(1);

        private static bool IsArmour(Tables t, string material) => material != null && System.Array.IndexOf(t.LeafBody.ArmourCover.Armour, material) >= 0;

        /// <summary>`cover[name]`'s truthiness: a part's list (an array: always), the hand's or the foot's stuff, the kit's main stuff, `quilted`.</summary>
        private static bool CoverHas(SideCover cover, string name)
        {
            switch (name)
            {
                case "trunk": case "upperArm": case "forearm": case "thigh": case "shank": return true;
                case "hand": return !string.IsNullOrEmpty(cover.Cover.Hand);
                case "foot": return !string.IsNullOrEmpty(cover.Cover.Foot);
                case "main": return !string.IsNullOrEmpty(cover.Main);
                case "quilted": return cover.Cover.Quilted;
                default: return false;
            }
        }

        /// <summary>A part coverage.js reads as a list; the hand's or the foot's stuff (a string) would throw there in the source (TypeError).</summary>
        private static string ListPart(string name)
        {
            if (name == "hand" || name == "foot") throw new System.InvalidOperationException("coverage.js: `" + name + "` is a stuff, not a list of pieces (the source throws a TypeError here)");
            return name;
        }

        private static SideCover SideOf(KitCover kit, string side) => kit == null ? null : side == "l" ? kit.L : side == "r" ? kit.R : null;

        /// <summary>COVERED_STUFF[material]: what a piece of another stuff stops (mail), or null.</summary>
        private static TableObject CoveredStuff(Tables t, string material) => material == null ? null : t.LeafBody.CoveredStuff.Obj(material);

        /// <summary>`record[key]` of a table record, null where absent or undefined.</summary>
        private static double? RecordNumber(TableRecord record, string key) => record != null && !record.IsUndefined(key) && record.Get(key) is double value ? value : (double?)null;

        /// <summary>
        /// protectionAt(gear, capsuleKey, along = null) (physics.js:969): what his kit stops where it struck (`along` the struck part, a to b; null
        /// for the part as a whole), with what it is made of there (`stuff`, where coverage is known) and whether that turns an edge.
        /// </summary>
        public static GuardOver ProtectionAt(Tables t, GearTraits gear, string capsuleKey, double? along = null) => ProtectionAt(t, gear, capsuleKey, along, null);

        /// <summary>The same where a blow lands on the surface <paramref name="struck"/> faces: a piece that does not go all round the part is there only on the side it covers.</summary>
        public static GuardOver ProtectionAt(Tables t, GearTraits gear, string capsuleKey, double? along, StruckSide struck)
        {
            // (Over a whole part it is the kit's and nothing else's: read once for each part of a kit.)
            if (along != null || struck != null) return MadeProtectionAt(t, gear, capsuleKey, along, struck);
            return gear.WholeGuard(t, capsuleKey) ?? gear.KeepWholeGuard(t, capsuleKey, MadeProtectionAt(t, gear, capsuleKey, null, null));
        }

        private static GuardOver MadeProtectionAt(Tables t, GearTraits gear, string capsuleKey, double? along, StruckSide struck)
        {
            GuardOver guard = GuardAt(t, gear, capsuleKey, along, struck);
            string stuff = StuffAt(t, gear, capsuleKey, along, struck);
            if (stuff == null) return Built(t, gear, capsuleKey, along, guard, null);
            string piece = along == null && stuff != "bare" ? WholeStuffAt(t, gear, capsuleKey) ?? stuff : stuff;
            bool? turns = guard.Worn == true && !IsArmour(t, piece) ? null : t.LeafBody.EdgeTurns.Bool(piece);
            guard = Built(t, gear, capsuleKey, along, guard, stuff);
            return turns == null || (guard.Deflects == true) == turns.Value ? guard.Copy().Set("stuff", stuff) : guard.Copy().Set("stuff", stuff).Set("deflects", turns.Value);
        }

        /// <summary>wholeStuffAt(gear, capsuleKey) (physics.js:987): what most of a part is covered by (coverage.js mostStuff); null where not known.</summary>
        private static string WholeStuffAt(Tables t, GearTraits gear, string capsuleKey)
        {
            string part = PartOf(capsuleKey);
            if (part == "head" || part == "Hand") return null;
            SideCover cover = SideOf(ArmourCoverOf(t, gear), SideOfKey(capsuleKey));
            string name = NameOf(part);
            return cover != null && CoverHas(cover, name) ? Coverage.MostStuff(t, cover.Cover, ListPart(name)) : null;
        }

        /// <summary>stuffAt(gear, capsuleKey, along) (physics.js:997): the armour piece's material over a place, 'bare' where none; null (undefined) where not known.</summary>
        private static string StuffAt(Tables t, GearTraits gear, string capsuleKey, double? along, StruckSide struck)
        {
            ArmourCoverTable armour = t.LeafBody.ArmourCover;
            string part = PartOf(capsuleKey);
            if (part == "head") return null;
            SideCover cover = SideOf(ArmourCoverOf(t, gear), SideOfKey(capsuleKey));
            if (cover == null) return null;
            if (part == "Hand" || part == "Forearm" && along != null && along.Value >= armour.HandFrom) return cover.Cover.Hand ?? "bare";
            if (part == "Shank" && along != null && along.Value >= armour.FootFrom) return cover.Cover.Foot ?? "bare";
            string name = NameOf(part);
            if (!CoverHas(cover, name)) return null;
            if (along == null) return Coverage.CoveredShare(t, cover.Cover, ListPart(name)) >= 0.5 ? cover.Main : "bare";
            CoverPiece over = Outermost(t, cover, name, along.Value, struck);
            return over?.Material ?? "bare";
        }

        /// <summary>`piecesAt(cover, name, along).length > 0`: whether any piece is drawn over the place.</summary>
        private static bool AnyPieceAt(ArmourCover cover, string part, double along)
        {
            List<CoverPiece> pieces = Coverage.PieceList(cover, part);
            for (int i = 0; i < pieces.Count; i++) if (along >= pieces[i].From && along <= pieces[i].To) return true;
            return false;
        }

        /// <summary>`piecesAt(cover, name, along).find((piece) => armour.includes(piece.material) || (cover.quilted && piece.material === 'cloth'))`.</summary>
        private static CoverPiece Outermost(Tables t, SideCover cover, string name, double along, StruckSide struck)
        {
            CoverPiece yielding = null;
            // (PiecesAt's filter and reverse, walked from the last drawn: the first that is armour or quilted cloth.)
            List<CoverPiece> pieces = Coverage.PieceList(cover.Cover, ListPart(name));
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                CoverPiece piece = pieces[i];
                if (!(along >= piece.From && along <= piece.To)) continue;
                if (!(IsArmour(t, piece.Material) || cover.Cover.Quilted && piece.Material == "cloth")) continue;
                // (A piece round only some of the part is not there on the side it leaves open; one that yields is met only where nothing else is.)
                if (piece.Reach != null)
                {
                    if (struck != null && !struck.Within(piece.Reach, along)) continue;
                    if (piece.Reach.Yields) { yielding = yielding ?? piece; continue; }
                }
                return piece;
            }
            return yielding;
        }

        /// <summary>
        /// armourPieceAt(gear, capsuleKey, along) (physics.js:1016): the armour piece drawn outermost at a place on him (its slot and material),
        /// for what wears there; null where coverage is not known or no armour is drawn there.
        /// </summary>
        public static CoverPiece ArmourPieceAt(Tables t, GearTraits gear, string capsuleKey, double? along, StruckSide struck = null)
        {
            string part = PartOf(capsuleKey);
            if (part == "head" || part == "Hand" || along == null) return null;
            SideCover cover = SideOf(ArmourCoverOf(t, gear), SideOfKey(capsuleKey));
            string name = NameOf(part);
            if (cover == null || !CoverHas(cover, name)) return null;
            return Outermost(t, cover, name, along.Value, struck);
        }

        /// <summary>
        /// Whether plate is what is met at a place on a part some of whose plate goes only part of the way round (a breastplate without a back); null for a kit with no such piece on the part,
        /// whose curve is its figure all over, as ever.
        /// </summary>
        public static bool? PlateAt(Tables t, GearTraits gear, string capsuleKey, double? along, StruckSide struck)
        {
            string part = PartOf(capsuleKey);
            if (part == "head" || part == "Hand" || along == null) return null;
            SideCover cover = SideOf(ArmourCoverOf(t, gear), SideOfKey(capsuleKey));
            string name = NameOf(part);
            if (cover == null || !CoverHas(cover, name)) return null;
            List<CoverPiece> pieces = Coverage.PieceList(cover.Cover, ListPart(name));
            bool sided = false;
            for (int i = 0; i < pieces.Count && !sided; i++) sided = pieces[i].Reach?.Sided == true;
            return sided ? Outermost(t, cover, name, along.Value, struck)?.Material == "steel" : (bool?)null;
        }

        /// <summary>guardAt(gear, capsuleKey, along) (physics.js:1026): the kit's guard, the foot's raised to what its shoe stops (FOOT_COVERS).</summary>
        private static GuardOver GuardAt(Tables t, GearTraits gear, string capsuleKey, double? along, StruckSide struck)
        {
            GuardOver guard = KitGuardAt(t, gear, capsuleKey, along, struck);
            FootCover shoe = gear.FootCover;
            if (shoe == null || along == null || along.Value < t.LeafBody.ArmourCover.FootFrom || !IsShank(capsuleKey)) return guard;
            if (shoe.Blunt <= (guard.Blunt ?? 0) && shoe.Cut <= (guard.Cut ?? 0) && shoe.Pierce <= (guard.Pierce ?? 0)) return guard;
            return guard.Copy().Set("blunt", Js.Max(guard.Blunt ?? 0, shoe.Blunt)).Set("cut", Js.Max(guard.Cut ?? 0, shoe.Cut)).Set("pierce", Js.Max(guard.Pierce ?? 0, shoe.Pierce));
        }

        /// <summary>`/^[lr]?Shank$/.test(capsuleKey)`.</summary>
        private static bool IsShank(string key) => key == "Shank" || key == "lShank" || key == "rShank";

        /// <summary>kitGuardAt(gear, capsuleKey, along) (physics.js:1036): the kit's figures over a place, its regions', its covered stuff's, or what is under.</summary>
        private static GuardOver KitGuardAt(Tables t, GearTraits gear, string capsuleKey, double? along, StruckSide struck)
        {
            double thick = 1;
            ArmourCoverTable armour = t.LeafBody.ArmourCover;
            OutfitProtection protection = gear.Protection;
            TableMap<OutfitGuard> regions = protection.Regions;
            string part = PartOf(capsuleKey);
            // The hand: its own key (a fist), or the far end of the forearm; the foot, the far end of the shank.
            bool atHand = part == "Hand" || part == "Forearm" && along != null && along.Value >= armour.HandFrom;
            bool atFoot = part == "Shank" && along != null && along.Value >= armour.FootFrom;
            string handKey = ReplaceFirst(capsuleKey, "Forearm", "Hand");
            OutfitGuard named = regions == null ? null : atHand ? regions[handKey] ?? regions["Hand"] : regions[capsuleKey] ?? regions[part];
            if (atHand && named == null && gear.HandCover != null) return GuardOver.Of(protection).Set("deflects", false).Set("bites", null).Spread(gear.HandCover);
            SideCover cover = SideOf(ArmourCoverOf(t, gear), SideOfKey(capsuleKey));
            // A part's `worn` figures, where they are the clothes on it: where a piece of armour drawn over the place guards it better, the
            // armour guards it as at a place the kit does not name.
            if (named?.Worn == true && cover != null && along != null && !atHand && !atFoot && part != "head" && part != "trunk")
            {
                string name = NameOf(part);
                CoverPiece over = null;
                if (CoverHas(cover, name))
                {
                    List<CoverPiece> pieces = Coverage.PieceList(cover.Cover, ListPart(name));
                    for (int i = pieces.Count - 1; i >= 0 && over == null; i--) if (along.Value >= pieces[i].From && along.Value <= pieces[i].To && IsArmour(t, pieces[i].Material)) over = pieces[i];
                }
                if (over != null)
                {
                    TableObject stuff = over.Material != cover.Main ? CoveredStuff(t, over.Material) : null;
                    double? cut = stuff != null ? stuff.Num("cut") : RecordNumber(protection, "cut");
                    if ((cut ?? 0) > (named.Cut ?? 0)) named = null;
                }
            }
            // A part the kit names keeps its figures where anything is drawn over it, or where the region says it is worn; else it is bare.
            if (named != null && cover != null && part != "head" && part != "trunk" && named.Worn != true && !atHand)
            {
                string name = NameOf(part);
                bool drawn = along == null ? Coverage.CoveredShare(t, cover.Cover, ListPart(name), any: true) >= 0.5 : AnyPieceAt(cover.Cover, ListPart(name), along.Value);
                if (CoverHas(cover, name) && !drawn) return Uncovered(t, gear, part);
            }
            if (named == null && cover != null && part != "head")
            {
                if (atFoot && string.IsNullOrEmpty(cover.Cover.Foot)) return Uncovered(t, gear, part);
                string name = NameOf(part);
                if (!atHand && !atFoot && CoverHas(cover, name))
                {
                    bool covered;
                    string material;
                    if (along == null)
                    {
                        covered = Coverage.CoveredShare(t, cover.Cover, ListPart(name)) >= 0.5;
                        material = cover.Main;
                    }
                    else
                    {
                        CoverPiece over = Outermost(t, cover, name, along.Value, struck);
                        covered = over != null;
                        material = over?.Material;
                        thick = over?.Thick ?? 1;
                    }
                    if (!covered) return Uncovered(t, gear, part);
                    TableObject stuff = material != cover.Main ? CoveredStuff(t, material) : null;
                    if (stuff != null) return GuardOver.Of(protection).Set("deflects", false).Set("bites", null).Spread(stuff);
                }
            }
            OutfitGuard own = named ?? (regions != null ? regions[Weapons.BulletRegion(capsuleKey)] : null);
            // (The source's other exit here, `gear.deflects === undefined ? gear.protection`, is closed by the census: GearTraits.Deflects is a plain
            // bool, always held, so the copy with `deflects` is the only one: REVIEW-2 F9.)
            if (own == null) return Thinned(t, GuardOver.Of(protection).Set("deflects", gear.Deflects), thick);
            // (A kit's `bites`, its plates' own glancing of a point, is the plates'; a region of other stuff says its own.)
            return Thinned(t, GuardOver.Of(protection).Set("deflects", gear.Deflects).Set("bites", null).Spread(own), thick);
        }

        /// <summary>
        /// The kit's plate where it is thinner (or thicker) than its figures are for: the energy its proof stands for, against an edge and a point, by its thickness to the power 1.6
        /// (<see cref="CoverPiece.ThickPower"/>); a blow is spread by the plate's stiffness and what is under it: `blunt` as it was.
        /// </summary>
        private static GuardOver Thinned(Tables t, GuardOver guard, double thick)
        {
            if (thick == 1) return guard;
            double proof = JsMath.Pow(thick, CoverPiece.ThickPower);
            return guard.Set("cut", Weapons.CutOfEdgeProof(t, Weapons.EdgeProofOf(t, guard.Cut) * proof)).Set("pierce", Weapons.PierceOfPuncture(t, Weapons.PunctureOf(t, guard.Pierce) * proof));
        }

        /// <summary>`text.replace(find, with)`: the first occurrence only.</summary>
        private static string ReplaceFirst(string text, string find, string with)
        {
            int at = text.IndexOf(find, System.StringComparison.Ordinal);
            return at < 0 ? text : text.Substring(0, at) + with + text.Substring(at + find.Length);
        }

        /// <summary>
        /// wornProtection(gear, capsuleKey, protection, worn) (physics.js:1086): the armour at a place as the blows taken there left it
        /// (armourwear.js armourWornAt): its proof against an edge and a point by `keep`, against a blunt blow by the root of it; a piece
        /// gone, what is under it.
        /// </summary>
        public static GuardOver WornProtection(Tables t, GearTraits gear, string capsuleKey, GuardOver protection, ArmourLeft worn)
        {
            if (worn.Keep >= 1 && !worn.Gone) return protection;
            string part = PartOf(capsuleKey);
            if (worn.Gone)
                return part == "head"
                    ? protection.Copy().Set("cut", 0.0).Set("pierce", 0.0).Set("blunt", (protection.Blunt ?? 0) * 0.5).Set("deflects", false)
                    : Uncovered(t, gear, part).Set("stuff", "bare");
            double soft = JsMath.Sqrt(worn.Keep);
            return protection.Copy().Set("cut", (protection.Cut ?? 0) * worn.Keep).Set("pierce", (protection.Pierce ?? 0) * worn.Keep).Set("blunt", (protection.Blunt ?? 0) * soft)
                .Set("deflects", worn.Keep > 0.9 ? (object)protection.Deflects : false);
        }

        /// <summary>uncovered(gear, part) (physics.js:1095): where nothing of the armour is over a place, the layer under it where it reaches (UNDER_ARMOUR), else nothing.</summary>
        private static GuardOver Uncovered(Tables t, GearTraits gear, string part)
        {
            UnderArmourSpec under = gear.Under;
            string zone = part == "trunk" ? "torso" : part;
            GuardOver bare = GuardOver.Of(gear.Protection).Set("blunt", 0.0).Set("cut", 0.0).Set("pierce", 0.0).Set("deflects", false).Set("bites", null).Set("regions", null);
            if (under?.Covers == null || System.Array.IndexOf(under.Covers, zone) < 0) return bare;
            OutfitGuard own = under.Regions != null ? under.Regions[zone] : null;
            return bare.Spread((TableRecord)own ?? under.Guard);
        }

        /// <summary>
        /// armourCoverOf(gear) (physics.js:1103): what covers each place on him (coverage.js), read once from his kit's armour as drawn and kept
        /// on the kit (the source's non-enumerable `coverCache`); null where it is not known.
        /// </summary>
        private static KitCover ArmourCoverOf(Tables t, GearTraits gear)
        {
            if (gear.CoverCached) return gear.CoverCache;
            Cover worn = gear.Cover;
            KitCover cover = null;
            bool alsoWhole = worn != null && worn.Also.Kind == JsKind.String && worn.Also.Text == "whole";
            CoverAlso also = worn != null ? AlsoOf(worn.Also) : null;
            ArmSleeves arms = worn?.Arms?.Sleeves;
            bool any = worn != null && (!string.IsNullOrEmpty(worn.Armor) || SolverPending.Truthy(worn.Also) || worn.Arms != null);
            if (any && Coverage.CoverageKnown(t, worn.Armor, also, arms, alsoWhole))
            {
                cover = new KitCover();
                for (int s = 0; s < 2; s++)
                {
                    string side = s == 0 ? "l" : "r";
                    ArmourCover each = Coverage.CoverageOf(t, worn.Armor, new CoverOptions { Fists = worn.Fists, Hands = worn.Hands, Feet = worn.Feet, Side = side, Also = also, AlsoWhole = alsoWhole, Arms = arms });
                    // The kit's own stuff: its trunk's outermost armour; a kit of quilting alone counts its cloth as its armour.
                    string main = "cloth";
                    for (int i = 0; i < each.Trunk.Count; i++) if (IsArmour(t, each.Trunk[i].Material)) main = each.Trunk[i].Material;
                    bool armoured = false;
                    string[] parts = CoverParts();
                    for (int p = 0; p < parts.Length && !armoured; p++)
                    {
                        List<CoverPiece> list = PartList(each, parts[p]);
                        for (int i = 0; i < list.Count && !armoured; i++) if (IsArmour(t, list[i].Material)) armoured = true;
                    }
                    each.Quilted = !armoured;
                    var sideCover = new SideCover { Cover = each, Main = main };
                    if (s == 0) cover.L = sideCover;
                    else cover.R = sideCover;
                }
            }
            gear.CoverCache = cover;
            gear.CoverCached = true;
            return cover;
        }

        private static List<CoverPiece> PartList(ArmourCover cover, string name)
        {
            switch (name)
            {
                case "trunk": return cover.Trunk;
                case "upperArm": return cover.UpperArm;
                case "forearm": return cover.Forearm;
                case "thigh": return cover.Thigh;
                default: return cover.Shank;
            }
        }

        /// <summary>A kit's `coverAlso` (gear.cover.also) as coverage.js reads it: each slot's pieces [from, to, stuff] (a skirt's [hem, stuff]); null for none or 'whole'.</summary>
        private static CoverAlso AlsoOf(JsValue also)
        {
            if (also.Kind != JsKind.Object || !(also.Object is TableMap<JsValue[][]> map)) return null;
            var made = new CoverAlso();
            for (int i = 0; i < map.Count; i++)
            {
                string slot = map.KeyAt(i);
                JsValue[][] pieces = map.ValueAt(i);
                var list = new AlsoPiece[pieces.Length];
                for (int p = 0; p < pieces.Length; p++)
                    list[p] = slot == "skirt"
                        ? new AlsoPiece { From = pieces[p][0].Number, Stuff = pieces[p][1].Text }
                        : new AlsoPiece { From = pieces[p][0].Number, To = pieces[p][1].Number, Stuff = pieces[p].Length > 2 ? pieces[p][2].Text : null };
                made.Slots[slot] = list;
            }
            return made;
        }
    }
}
