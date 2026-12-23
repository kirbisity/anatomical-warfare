// src/outfits.js:3845-4185 (slice C6b.2): the helmet slot (a kit's helm worn as a piece of its own), the cards of what a man wears, the arm slot
// (a kit's arm guard as a piece), and the armour tiers. See Outfits.cs.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Hacs.Sim.Armour;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    /// <summary>
    /// helmPiece's result (outfits.js:3866), private to the module: `{ kind, design, head, spec, helmet, guard, bullet }`. A fresh object each call;
    /// `Head` the design's own head piece, `Spec` the set's spec (setSpec), `Helmet` HELMETS' or the set's (or NO_HELMET), `Guard` a fresh object.
    /// </summary>
    internal sealed class HelmPiece
    {
        public string Kind;
        public double Design;
        public OutfitDesignHead Head;
        public OutfitSpec Spec;
        public HelmetSpec Helmet;
        public OutfitGuard Guard;
        public double Bullet;
    }

    public static partial class Outfits
    {
        // ---- outfits.js:3845 the helmet slot -----------------------------------------------------------------------------------------------

        /// <summary>wornHelm(inputs) (outfits.js:3845): the helm of another kit worn over this one (`outfit.helm`), or null.</summary>
        private static HelmPiece WornHelm(Tables t, MemoTables memo, IOutfitInputs inputs)
        {
            BodyOutfitKit from = inputs.Outfit?.Helm;
            if (from == null) return null;
            return OutfitOf(t, from.Kind) != null ? HelmPieceOf(t, memo, from.Kind, from.Design ?? 0) : null;
        }

        /// <summary>A fresh `{ ...NO_PROTECTION, ...spec.protection }` tempered in the spec's metal (outfits.js:3861, :4013, :4456).</summary>
        private static OutfitProtection OwnProtection(Tables t, MemoTables memo, OutfitSpec spec) =>
            Tempered(t, Spread(memo.Outfits.NoProtection, spec.Protection), spec.Metal ?? "iron", spec.MetalTo);

        /// <summary>helmPiece(kind, design) (outfits.js:3854): a kit's helm as a piece worn on its own, or null for a design with no head piece.</summary>
        private static HelmPiece HelmPieceOf(Tables t, MemoTables memo, string kind, double design)
        {
            OutfitDesign[] designs = DesignsOf(t, kind);
            double at = Js.Max(0, Js.Min(designs.Length - 1, design));
            OutfitDesignHead head = Must(JsObj.At(designs, at), "OUTFITS[" + kind + "].designs[" + Num(at) + "]").Head;
            if (head == null) return null;
            OutfitSpec spec = SetSpec(t, memo, kind, SetOfDesign(t, memo, kind, at).Key);
            // (In its own kit's metal, wherever it is worn: ARMOUR_METALS.)
            OutfitProtection protection = OwnProtection(t, memo, spec);
            // The head as its own kit guards it (physics.js kitGuardAt): the kit's whole and its `deflects`, under what its head region names.
            OutfitGuard region = JsObj.At(protection.Regions, "head");
            OutfitGuard guard = GuardOf(Figure(protection, "blunt", protection.Blunt), Figure(protection, "cut", protection.Cut), Figure(protection, "pierce", protection.Pierce),
                spec.Deflects == true);
            if (region != null) guard = OutfitGuard.JsSpread(guard, region);
            // (`...(protection.bites === undefined ? {} : { bites })`: no kit with `bites` lacks a head region today.)
            else if (protection.Bites.HasValue) guard = OutfitGuard.JsWith(guard, ("bites", protection.Bites.Value));
            OutfitProtectionBullet bullet = protection.Bullet;
            return new HelmPiece
            {
                Kind = kind, Design = at, Head = head, Spec = spec,
                Helmet = spec.Helmet ?? JsObj.At(t.Outfits.Helmets, head.Kind) ?? memo.Outfits.NoHelmet,
                Guard = guard, Bullet = Figure(bullet, "head", bullet?.Head ?? 0) ?? 0,
            };
        }

        /// <summary>helmKey(head) (outfits.js:3870): a head piece's key in HELM_NAMES: its kind, `:design` or `:style`, and '+mask' with a face mask.</summary>
        private static string HelmKey(OutfitDesignHead head)
        {
            string variant = head.Design ?? head.Style;
            return (head.Kind ?? "undefined") + (JsObj.Truthy(variant) ? ":" + variant : "") + (Truthy(head.Mask) ? "+mask" : "");
        }

        /// <summary>helmTier(piece) (outfits.js:3878): a helm's tier by its guard; a figure it leaves unnamed (not finite) its kit's whole.</summary>
        private static string HelmTier(MemoTables memo, HelmPiece piece)
        {
            OutfitProtection whole = Spread(memo.Outfits.NoProtection, piece.Spec.Protection);
            double? Finite(double? own, string kind, double wholeFigure) =>
                own.HasValue && !double.IsNaN(own.Value) && !double.IsInfinity(own.Value) ? own : Figure(whole, kind, wholeFigure);
            OutfitGuard guard = OutfitGuard.JsLiteral(("blunt", Undef(Finite(piece.Guard.Blunt, "blunt", whole.Blunt))), ("cut", Undef(Finite(piece.Guard.Cut, "cut", whole.Cut))),
                ("pierce", Undef(Finite(piece.Guard.Pierce, "pierce", whole.Pierce))), ("deflects", Undef(piece.Guard.IsUndefined("deflects") ? null : (object)piece.Guard.Deflects)));
            return ArmourTier(guard);
        }

        /// <summary>
        /// helmChoices() (outfits.js:3888): the helms the helmet slot offers, one of each, under the factions (the same read-only list each call,
        /// memoised per world): `{ kind, design, key, name, faction, kg, tier }`. Not a helm bolted to its breastplate, nor a machine's head, nor one
        /// under 0.8 kg.
        /// </summary>
        public static IReadOnlyList<SlotChoice> HelmChoices(Tables t, MemoTables memo)
        {
            OutfitsMemo own = memo.Outfits;
            if (own.HelmChoiceList != null) return own.HelmChoiceList;
            var seen = new OrderedSet<string>();
            var list = new List<SlotChoice>();
            PickableSet[] sets = PickableSets(t, memo);
            for (int i = 0; i < sets.Length; i++)
            {
                PickableSet each = sets[i];
                OutfitSpec spec = SetSpec(t, memo, each.Kind, each.Key);
                if (spec.HeadLocked == true || spec.Machine == true) continue;
                HelmPiece piece = HelmPieceOf(t, memo, each.Kind, FirstDesignOf(t, memo, each.Kind, each.Key) ?? double.NaN);
                if (piece == null || piece.Helmet.Mass < HelmSlotMinKg) continue;
                string key = HelmKey(piece.Head);
                if (seen.Contains(key)) continue;
                seen.Add(key);
                list.Add(new SlotChoice(each.Kind, piece.Design, key, JsObj.At(t.OutfitSets.HelmNames, key) ?? each.Name, each.Faction, piece.Helmet.Mass, HelmTier(memo, piece)));
            }
            own.HelmChoiceList = new ReadOnlyCollection<SlotChoice>(list.ToArray());
            return own.HelmChoiceList;
        }

        /// <summary>helmSlotOf(inputs) (outfits.js:3906): 'own', 'none' (bare-headed), or the key of the helm worn.</summary>
        public static string HelmSlotOf(Tables t, MemoTables memo, IOutfitInputs inputs)
        {
            if (inputs.Outfit?.BareHead == true) return "none";
            HelmPiece helm = WornHelm(t, memo, inputs);
            return helm != null ? HelmKey(helm.Head) : "own";
        }

        /// <summary>`inputs.outfit ??= { kind: 'boxing', design: 0 }`.</summary>
        private static BodyOutfit EnsureOutfit(IOutfitInputs inputs)
        {
            if (inputs.Outfit == null) inputs.Outfit = BodyOutfit.JsLiteral(("kind", "boxing"), ("design", 0.0));
            return inputs.Outfit;
        }

        /// <summary>A slot's `{ kind: choice.kind, design: choice.design }`.</summary>
        private static BodyOutfitKit KitOf(SlotChoice choice) => BodyOutfitKit.JsLiteral(("kind", choice.Kind), ("design", choice.Design));

        /// <summary>setHelmSlot(inputs, key) (outfits.js:3913): the helmet slot set to 'own', 'none' or a helmChoices key; writes `outfit.helm`, `outfit.bareHead`.</summary>
        public static void SetHelmSlot(Tables t, MemoTables memo, IOutfitInputs inputs, string key)
        {
            BodyOutfit outfit = EnsureOutfit(inputs);
            outfit.JsDelete("helm");
            outfit.JsDelete("bareHead");
            if (key == "none")
            {
                outfit.BareHead = true;
                outfit.SetKey("bareHead");
            }
            IReadOnlyList<SlotChoice> choices = HelmChoices(t, memo);
            for (int i = 0; i < choices.Count; i++)
            {
                if (choices[i].Key != key) continue;
                outfit.Helm = KitOf(choices[i]);
                outfit.SetKey("helm");
                return;
            }
        }

        /// <summary>helmCardOf(inputs) (outfits.js:3923): the helm a fighter has on as a card shows it, or null for his set's own.</summary>
        public static HelmCard HelmCardOf(Tables t, MemoTables memo, IOutfitInputs inputs)
        {
            if (inputs.Outfit?.BareHead == true) return new HelmCard("No helmet", 0, "bare", GuardOf(0, 0, 0, null));
            HelmPiece helm = WornHelm(t, memo, inputs);
            if (helm == null) return null;
            return new HelmCard(JsObj.At(t.OutfitSets.HelmNames, HelmKey(helm.Head)) ?? helm.Spec.Label, helm.Helmet.Mass,
                helm.Helmet.Face ?? (Truthy(helm.Head.Mask) ? "closed" : "open"), helm.Guard);
        }

        /// <summary>wornCard(inputs, bodyKg = 75) (outfits.js:3931): the card of the kit a fighter has on, with his arm slot's piece and helm slot's helm.</summary>
        public static KitCard WornCard(Tables t, MemoTables memo, IOutfitInputs inputs, double bodyKg = 75)
        {
            OutfitWorn worn = OutfitOf(t, memo, inputs);
            KitCard setOwn = SetCard(t, memo, worn.Kind, worn.SetKey, bodyKg);
            ArmPiece arms = ArmsChanged(t, memo, inputs, worn.Kind, worn.Design);
            KitCard card = arms != null ? ArmedCard(t, memo, setOwn, arms, ArmPieceOf(t, memo, worn.Kind, worn.Design), inputs, bodyKg) : setOwn;
            HelmCard helm = HelmCardOf(t, memo, inputs);
            if (helm == null) return card;
            return card.WithHelm(helm.Name, helm.Head, helm.Kg, helm.Face, Js.Max(0, card.Kg + helm.Kg - card.HelmetKg));
        }

        /// <summary>armedCard(card, arms, own, inputs, bodyKg) (outfits.js:3943): a set's card with the arm slot's piece in place of its own.</summary>
        private static KitCard ArmedCard(Tables t, MemoTables memo, KitCard card, ArmPiece arms, ArmPiece own, IOutfitInputs inputs, double bodyKg)
        {
            TableMap<OutfitGuard> regions = arms.Regions;
            OutfitGuard guard = Must(regions["UpperArm"] ?? regions["rUpperArm"] ?? regions["lUpperArm"], "the arm piece's upper arm");
            string name;
            if (ReferenceEquals(arms, NoArms(t, memo))) name = "No arm guard";
            else
            {
                OutfitSet found = null;
                IReadOnlyList<OutfitSet> sets = OutfitSets(t, memo, arms.Kind);
                for (int i = 0; i < sets.Count && found == null; i++) if (JsObj.Includes(sets[i].Designs, arms.Design)) found = sets[i];
                name = found?.Name ?? arms.Spec.Label;
            }
            return card.WithArms(name, ArmSlotOf(t, inputs), GuardOf(guard.Blunt ?? 0, guard.Cut ?? 0, guard.Pierce ?? 0, null),
                Js.Max(0, card.Kg + (arms.ExtraMass - own.ExtraMass) * bodyKg));
        }

        // ---- outfits.js:3974 the arm slot ----------------------------------------------------------------------------------------------------

        /// <summary>ARM_SIDES[i] (outfits.js:3971): 'l', then 'r'.</summary>
        private static string Side(int i) => i == 0 ? "l" : "r";

        /// <summary>
        /// tableSide(kind, slot, side) (outfits.js:3974): the pieces of an armour kind's slot on a side, or null: the table's own list of pieces
        /// (`forSide`, the ARMOR_KINDS node itself), or a lone piece in a new array (`[forSide]`, a node made here).
        /// </summary>
        private static DataNode TableSide(DataNode kind, string slot, string side)
        {
            DataNode value = kind == null ? null : ArmourKinds.Prop(kind, slot);
            if (!ArmourKinds.Truthy(value)) return null;
            DataNode forSide = value.IsArray ? value : value.IsObject ? ArmourKinds.Prop(value, side) : null;
            if (!ArmourKinds.Truthy(forSide)) return null;
            if (forSide.IsArray && forSide.Count > 0 && forSide[0].IsArray) return forSide;
            return new DataNode(null, new List<DataNode> { forSide }, false);
        }

        /// <summary>armsIntegral(spec, look) (outfits.js:3983): whether a kit's arms are of a piece with its body.</summary>
        private static bool ArmsIntegral(Tables t, OutfitSpec spec, OutfitDesign look)
        {
            string kind = look.Armor?.Kind;
            JsValue coverAlso = spec.CoverAlso;
            if (spec.Machine == true || (coverAlso.Kind == JsKind.String && coverAlso.Text == "whole") || spec.HeadLocked == true) return true;
            // Arms the table does not draw: a harness drawn whole (coverage.js FULL), a kit whose own module draws them (`coverAlso`'s arms).
            if (JsObj.Truthy(kind) && t.LeafBody.ArmorKinds.Kind(kind) == null) return true;
            if (coverAlso.Object is TableMap<JsValue[][]> also && (also["upperArm"] != null || also["forearm"] != null)) return true;
            // Mail sleeves on a mail body: one garment, the hauberk's sleeves woven on.
            ArmourCover cover = Coverage.CoverageOf(t, kind, new CoverOptions { Fists = spec.Fists, Hands = spec.Hands });
            bool mailArms = false;
            for (int i = 0; i < cover.UpperArm.Count && !mailArms; i++) mailArms = cover.UpperArm[i].Material == "mail";
            for (int i = 0; i < cover.Forearm.Count && !mailArms; i++) mailArms = cover.Forearm[i].Material == "mail";
            if (!mailArms) return false;
            for (int i = 0; i < cover.Trunk.Count; i++) if (cover.Trunk[i].Material == "mail") return true;
            return false;
        }

        private static bool IsArmour(Tables t, string material) => JsObj.Includes(t.LeafBody.ArmourCover.Armour, material);

        private static List<CoverPiece> PiecesOf(ArmourCover cover, string name) => name == "upperArm" ? cover.UpperArm : cover.Forearm;

        /// <summary>`{ ...COVERED_STUFF[stuff], deflects: false }` (a table object of the leaf tables: its keys and figures in order).</summary>
        private static OutfitGuard StuffGuard(TableObject stuff)
        {
            string[] keys = stuff.Keys();
            var entries = new (string Key, object Value)[keys.Length + 1];
            for (int i = 0; i < keys.Length; i++) entries[i] = (keys[i], stuff.Num(keys[i]));
            entries[keys.Length] = ("deflects", false);
            return OutfitGuard.JsLiteral(entries);
        }

        /// <summary>
        /// armPieceOf(kind, design) (outfits.js:4001): a kit's arm guard as a piece, memoised per world by `kind/design` (the same object each time):
        /// its table, its figures at each arm part (in its own metal), hand cover, gaps of the elbow, weight, and tier.
        /// </summary>
        public static ArmPiece ArmPieceOf(Tables t, MemoTables memo, string kind, double design)
        {
            OutfitsMemo memos = memo.Outfits;
            string id = (kind ?? "undefined") + "/" + Num(design);
            if (memos.ArmPieces.TryGetValue(id, out ArmPiece known)) return known;
            OutfitDesign[] designs = DesignsOf(t, kind);
            double at = Js.Max(0, Js.Min(designs.Length - 1, design));
            OutfitDesign look = Must(JsObj.At(designs, at), "OUTFITS[" + kind + "].designs[" + Num(at) + "]");
            OutfitSpec spec = SetSpec(t, memo, kind, SetOfDesign(t, memo, kind, at).Key);
            string armorKind = look.Armor?.Kind;
            DataNode armour = t.LeafBody.ArmorKinds.Kind(armorKind);
            var table = new ArmTable(new ArmSides(TableSide(armour, "upperArm", "l"), TableSide(armour, "upperArm", "r")),
                new ArmSides(TableSide(armour, "forearm", "l"), TableSide(armour, "forearm", "r")));
            bool coverKnown = armour != null;
            string fists = spec.Fists, hands = spec.Hands;
            var cover = new ArmourCover[2];
            for (int i = 0; i < 2; i++) cover[i] = Coverage.CoverageOf(t, armorKind, new CoverOptions { Fists = fists, Hands = hands, Side = Side(i), Arms = table.Sleeves });
            OutfitProtection protection = OwnProtection(t, memo, spec);
            // (A protection has no `deflects`: `protection.deflects ?? spec.deflects` is the spec's.)
            OutfitGuard whole = GuardOf(Figure(protection, "blunt", protection.Blunt), Figure(protection, "cut", protection.Cut), Figure(protection, "pierce", protection.Pierce),
                spec.Deflects == true);
            TableMap<OutfitGuard> own = protection.Regions;
            var trunkArmour = new List<CoverPiece>();
            for (int i = 0; i < cover[0].Trunk.Count; i++) if (IsArmour(t, cover[0].Trunk[i].Material)) trunkArmour.Add(cover[0].Trunk[i]);
            string main = trunkArmour.Count > 0 ? trunkArmour[trunkArmour.Count - 1].Material : "cloth";
            var regions = new Guards();
            var stuffs = new OrderedSet<string>();
            double covered = 0;
            for (int s = 0; s < 2; s++)
            {
                string side = Side(s);
                for (int p = 0; p < 2; p++)
                {
                    string part = p == 0 ? "UpperArm" : "Forearm";
                    string name = p == 0 ? "upperArm" : "forearm";
                    OutfitGuard named = JsObj.At(own, side + part) ?? JsObj.At(own, part);
                    var pieces = new List<CoverPiece>();
                    List<CoverPiece> all = PiecesOf(cover[s], name);
                    for (int i = 0; i < all.Count; i++) if (IsArmour(t, all[i].Material)) pieces.Add(all[i]);
                    for (int i = 0; i < pieces.Count; i++) stuffs.Add(pieces[i].Material);
                    // (Unnamed, its figures are the kit's limbs', else its whole; a piece of another stuff than the kit's own, that stuff's.)
                    TableObject stuff = null;
                    if (named == null && pieces.Count > 0)
                    {
                        bool same = true;
                        for (int i = 0; i < pieces.Count && same; i++) same = pieces[i].Material == pieces[0].Material;
                        if (same && pieces[0].Material != main) stuff = t.LeafBody.CoveredStuff.Obj(pieces[0].Material);
                    }
                    OutfitGuard figures = named ?? (stuff != null ? StuffGuard(stuff) : JsObj.At(own, "limb") ?? whole);
                    regions.Set(side + part, OutfitGuard.JsWith(figures));
                    // (Armour the table draws as cloth but the kit names as worn armour, proof against an edge: the gladiator's manica.)
                    bool worn = named != null && named.Worn == true && (named.Cut ?? 0) >= 0.5;
                    covered += Coverage.CoveredShare(t, cover[s], name, worn);
                }
                OutfitGuard hand = JsObj.At(own, side + "Hand") ?? JsObj.At(own, "Hand");
                if (hand != null) regions.Set(side + "Hand", hand);
                else if (spec.Fists == "gauntlet") regions.Set(side + "Hand", OutfitGuard.JsWith(whole));
            }
            // (The same both sides: one sideless region, as kits name them, so a layer under the kit, layeredProtection, lies under it.)
            string[] parts = t.Outfits.ArmSlot.Parts;
            for (int p = 0; p < parts.Length; p++)
            {
                OutfitGuard l = regions["l" + parts[p]], r = regions["r" + parts[p]];
                if (l != null && r != null && JsObj.Json(l) == JsObj.Json(r))
                {
                    regions.Set(parts[p], l);
                    regions.Delete("l" + parts[p]);
                    regions.Delete("r" + parts[p]);
                }
            }
            HandCover handCover = HandCoverOf(t, spec);
            OutfitGaps gaps = spec.Gaps;
            OutfitGuard best = null;
            for (int s = 0; s < 2; s++)
            {
                OutfitGuard upper = regions[Side(s) + "UpperArm"] ?? regions["UpperArm"];
                OutfitGuard fore = regions[Side(s) + "Forearm"] ?? regions["Forearm"];
                // ([...].reduce((a, b) => ((b.cut ?? 0) > (a.cut ?? 0) ? b : a)): the first is the start.
                best = best == null ? upper : (upper.Cut ?? 0) > (best.Cut ?? 0) ? upper : best;
                best = (fore.Cut ?? 0) > (best.Cut ?? 0) ? fore : best;
            }
            string onlyStuff = null;
            if (stuffs.Count == 1) foreach (string one in stuffs) onlyStuff = one; // js-for-of
            OutfitGaps elbow = OutfitGaps.JsLiteral(("closed", Pick(t, ZonesOf(gaps, "closed"))), ("mail", JsValue.OfObject(Pick(t, ZonesOf(gaps, "mail")))), ("hung", gaps?.Hung));
            if (gaps?.Wide != null) elbow = OutfitGaps.JsWith(elbow, ("wide", System.Array.FindAll(gaps.Wide, zone => JsObj.Includes(t.Outfits.ArmSlot.Zones, zone))));
            var piece = new ArmPiece(kind, at, spec, table, regions.ToMap(), handCover, fists, hands, elbow,
                (spec.ExtraMass ?? 0) * t.Outfits.ArmSlot.Share * (covered / 4), coverKnown && covered > 0, ArmsIntegral(t, spec, look), coverKnown,
                covered > 0 ? ArmourTier(best, onlyStuff) : "none");
            memos.ArmPieces[id] = piece;
            return piece;
        }

        /// <summary>`HAND_COVERS[spec.hands ?? (spec.fists === 'gauntlet' ? 'gauntlet' : 'bare')] ?? null` (outfits.js:4046, :4465).</summary>
        private static HandCover HandCoverOf(Tables t, OutfitSpec spec) =>
            JsObj.At(t.Outfits.HandCovers, spec.Hands ?? (spec.Fists == "gauntlet" ? "gauntlet" : "bare"));

        /// <summary>`pick(list)` of armPieceOf (outfits.js:4047): ARM_SLOT.zones itself for 'all', else the list's zones that are the slot's (a new array).</summary>
        private static string[] Pick(Tables t, JsValue list)
        {
            string[] zones = t.Outfits.ArmSlot.Zones;
            if (list.Kind == JsKind.String && list.Text == "all") return zones;
            var picked = new List<string>();
            if (list.Object is string[] own) for (int i = 0; i < own.Length; i++) if (JsObj.Includes(zones, own[i])) picked.Add(own[i]);
            return picked.ToArray();
        }

        /// <summary>wornArms(inputs) (outfits.js:4063): the arm piece in a man's arm slot (`outfit.arms`), or null for his kit's own.</summary>
        private static ArmPiece WornArms(Tables t, MemoTables memo, IOutfitInputs inputs)
        {
            BodyOutfitKit from = inputs.Outfit?.Arms;
            if (from == null) return null;
            return OutfitOf(t, from.Kind) != null ? ArmPieceOf(t, memo, from.Kind, from.Design ?? 0) : null;
        }

        /// <summary>outfits.js:4069 NO_ARMS: no arm guard, the arms bare but for what is under the kit (one object per world, made at first use).</summary>
        public static ArmPiece NoArms(Tables t, MemoTables memo)
        {
            OutfitsMemo own = memo.Outfits;
            if (own.NoArms != null) return own.NoArms;
            var table = new ArmTable(new ArmSides(null, null), new ArmSides(null, null));
            var regions = new Guards();
            string[] parts = t.Outfits.ArmSlot.Parts;
            for (int s = 0; s < 2; s++)
                for (int p = 0; p < parts.Length; p++) regions.Set(Side(s) + parts[p], GuardOf(0, 0, 0, false));
            own.NoArms = new ArmPiece(table, regions.ToMap(), t.Outfits.HandCovers["bare"],
                OutfitGaps.JsLiteral(("closed", new string[0]), ("mail", JsValue.OfObject(new string[0])), ("hung", null)));
            return own.NoArms;
        }

        /// <summary>armSlotOpen(kind, design) (outfits.js:4076): whether a kit's body may take another arm guard.</summary>
        public static bool ArmSlotOpen(Tables t, MemoTables memo, string kind, double design)
        {
            ArmPiece piece = ArmPieceOf(t, memo, kind, design);
            return piece.CoverKnown && !piece.Integral;
        }

        /// <summary>armsChanged(inputs, kind, design) (outfits.js:4082): the piece in his arm slot as it bears on him: the piece, NO_ARMS, or null.</summary>
        private static ArmPiece ArmsChanged(Tables t, MemoTables memo, IOutfitInputs inputs, string kind, double design)
        {
            BodyOutfit outfit = inputs.Outfit;
            if (outfit?.BareArms != true && outfit?.Arms == null) return null;
            if (!ArmSlotOpen(t, memo, kind, design)) return null;
            return outfit.BareArms == true ? NoArms(t, memo) : WornArms(t, memo, inputs);
        }

        /// <summary>armSlotPieces(inputs) (outfits.js:4089): `{ worn, own }` where the arm slot holds another piece or none, else null.</summary>
        public static ArmSlotPieces ArmSlotPiecesOf(Tables t, MemoTables memo, IOutfitInputs inputs)
        {
            OutfitWorn outfit = OutfitOf(t, memo, inputs);
            ArmPiece worn = ArmsChanged(t, memo, inputs, outfit.Kind, outfit.Design);
            return worn != null ? new ArmSlotPieces(worn, ArmPieceOf(t, memo, outfit.Kind, outfit.Design)) : null;
        }

        /// <summary>ARM_REGION.test(key) (outfits.js:3970): /^[lr]?(UpperArm|Forearm|Hand)$/.</summary>
        private static bool IsArmRegion(string key)
        {
            string rest = key.Length > 0 && (key[0] == 'l' || key[0] == 'r') ? key.Substring(1) : key;
            return rest == "UpperArm" || rest == "Forearm" || rest == "Hand" || key == "UpperArm" || key == "Forearm" || key == "Hand";
        }

        /// <summary>armedBy(protection, arms) (outfits.js:4096): a kit's protection with the arm slot's piece on the arms.</summary>
        private static OutfitProtection ArmedBy(OutfitProtection protection, ArmPiece arms)
        {
            var regions = new Guards();
            TableMap<OutfitGuard> own = protection.Regions;
            if (own != null) for (int i = 0; i < own.Count; i++) if (!IsArmRegion(own.KeyAt(i))) regions.Set(own.KeyAt(i), own.ValueAt(i));
            TableMap<OutfitGuard> piece = arms.Regions;
            for (int i = 0; i < piece.Count; i++) regions.Set(piece.KeyAt(i), piece.ValueAt(i));
            // (A hand the piece covers with a cover of its own, HAND_COVERS, is left to it; a hand it leaves bare, bare.)
            if (arms.HandCover == null && piece["lHand"] == null && piece["Hand"] == null)
                for (int s = 0; s < 2; s++) regions.Set(Side(s) + "Hand", GuardOf(0, 0, 0, false));
            return OutfitProtection.JsWith(protection, ("regions", regions.ToMap()));
        }

        /// <summary>`(zones ?? []).filter(keep)` over a gaps list.</summary>
        private static List<string> Kept(string[] zones, Func<string, bool> keep)
        {
            var kept = new List<string>();
            if (zones != null) for (int i = 0; i < zones.Length; i++) if (keep(zones[i])) kept.Add(zones[i]);
            return kept;
        }

        /// <summary>A gaps list read as the source reads `gaps?.[list]`: the closed list, or mail's (a list, or 'all').</summary>
        private static JsValue ZonesOf(OutfitGaps gaps, string list)
        {
            if (gaps == null || gaps.IsUndefined(list)) return JsValue.Undefined;
            return list == "mail" ? gaps.Mail : JsValue.OfObject(gaps.Closed);
        }

        /// <summary>
        /// `{ ...gaps, closed, mail, hung }` (gapsWithHelm, gapsWithArms): gaps (null: `{}`) with its lists as given; `hung` set (non-null) or deleted
        /// (null) where <paramref name="hungChanged"/>.
        /// </summary>
        private static OutfitGaps GapsWith(OutfitGaps gaps, JsValue closed, JsValue mail, bool hungChanged, TableMap<OutfitGuard> hung)
        {
            OutfitGaps made = OutfitGaps.JsWith(gaps ?? OutfitGaps.JsLiteral(), ("closed", ClosedValue(closed)), ("mail", mail));
            if (!hungChanged) return made;
            if (hung != null) return OutfitGaps.JsWith(made, ("hung", hung));
            if (!made.Has("hung")) return made;
            // `delete out.hung`: the object again without the key.
            var entries = new List<(string Key, object Value)>();
            for (int i = 0; i < made.Keys.Count; i++)
            {
                string key = made.Keys[i];
                if (key == "hung") continue;
                entries.Add((key, made.IsUndefined(key) ? JsValue.Undefined : key == "mail" ? made.Mail : made.Get(key)));
            }
            return OutfitGaps.JsLiteral(entries.ToArray());
        }

        /// <summary>A `closed` list for OutfitGaps (a string[]; the 'all' a kit's closed never is would not fit it).</summary>
        private static object ClosedValue(JsValue closed)
        {
            if (closed.Kind == JsKind.String) throw new InvalidOperationException("outfits.js: gaps.closed 'all' (no kit has one) has no typed form: OutfitGaps.closed is a list");
            return closed.Object;
        }

        /// <summary>gapsWithArms(gaps, arms) (outfits.js:4105): the kit's gaps with the arm slot's piece's elbow and what hangs off the arm.</summary>
        private static OutfitGaps GapsWithArms(Tables t, OutfitGaps gaps, ArmPiece arms)
        {
            string[] zones = t.Outfits.ArmSlot.Zones;
            OutfitGaps armGaps = arms.Gaps;
            JsValue Zones(string list)
            {
                JsValue own = ZonesOf(gaps, list);
                if (own.Kind == JsKind.String && own.Text == "all") return own;
                List<string> kept = Kept(own.Object as string[], zone => !JsObj.Includes(zones, zone));
                if (ZonesOf(armGaps, list).Object is string[] more) kept.AddRange(more);
                // (A new array each time, as the JS spread makes: .NET's List.ToArray hands every empty list one shared array.)
                var fresh = new string[kept.Count];
                kept.CopyTo(fresh);
                return JsValue.OfObject(fresh);
            }
            return WideOf(GapsWith(gaps, Zones("closed"), Zones("mail"), true, armGaps.Hung), gaps, armGaps, zone => JsObj.Includes(zones, zone));
        }

        /// <summary>
        /// armChoices() (outfits.js:4119): the arm guards the arm slot offers, one of each drawn alike (the same read-only list each call, memoised
        /// per world): `{ kind, design, key, name, faction, kg, tier }`.
        /// </summary>
        public static IReadOnlyList<SlotChoice> ArmChoices(Tables t, MemoTables memo)
        {
            OutfitsMemo own = memo.Outfits;
            if (own.ArmChoiceList != null) return own.ArmChoiceList;
            var seen = new OrderedSet<string>();
            var list = new List<SlotChoice>();
            PickableSet[] sets = PickableSets(t, memo);
            for (int i = 0; i < sets.Length; i++)
            {
                PickableSet each = sets[i];
                double design = FirstDesignOf(t, memo, each.Kind, each.Key) ?? double.NaN;
                ArmPiece piece = ArmPieceOf(t, memo, each.Kind, design);
                if (piece.Integral || !piece.Armour) continue;
                string key = ArmKey(t, each.Kind, design);
                // (Two kits with the same arm guard, drawn and guarding alike, offer it once: the Han foot and horse.)
                string armorKind = Must(JsObj.At(t.Outfits.Outfits[each.Kind].Designs, design), "the design").Armor?.Kind;
                string same = (armorKind ?? "undefined") + "|" + JsObj.Json(piece.Regions) + "|" + Js.ToFixed(piece.ExtraMass, 4);
                if (seen.Contains(same) || seen.Contains(key)) continue;
                seen.Add(same);
                seen.Add(key);
                list.Add(new SlotChoice(each.Kind, design, key, JsObj.At(t.OutfitSets.ArmNames, armorKind) ?? each.Name, each.Faction, piece.ExtraMass * HelmSlotBodyKg, piece.Tier));
            }
            own.ArmChoiceList = new ReadOnlyCollection<SlotChoice>(list.ToArray());
            return own.ArmChoiceList;
        }

        /// <summary>armKey(kind, design) (outfits.js:4140): `${armour kind}:${kit}` ('undefined:kit' for a design or an armour it lacks).</summary>
        private static string ArmKey(Tables t, string kind, double design)
        {
            string armorKind = JsObj.At(DesignsOf(t, kind), design)?.Armor?.Kind;
            return (armorKind ?? "undefined") + ":" + kind;
        }

        private static ChoicesOfTier[] ByTier(Tables t, IReadOnlyList<SlotChoice> choices)
        {
            var tiers = new List<ChoicesOfTier>();
            string[] names = t.Outfits.ArmourTiers;
            for (int i = 0; i < names.Length; i++)
            {
                var list = new List<SlotChoice>();
                for (int c = 0; c < choices.Count; c++) if (choices[c].Tier == names[i]) list.Add(choices[c]);
                if (list.Count > 0) tiers.Add(new ChoicesOfTier(names[i], list.ToArray()));
            }
            return tiers.ToArray();
        }

        /// <summary>helmChoicesByTier() (outfits.js:4145): the helms by tier, lightest first; tiers with none left out.</summary>
        public static ChoicesOfTier[] HelmChoicesByTier(Tables t, MemoTables memo) => ByTier(t, HelmChoices(t, memo));

        /// <summary>armChoicesByTier() (outfits.js:4150): the arm guards by tier, lightest first; tiers with none left out.</summary>
        public static ChoicesOfTier[] ArmChoicesByTier(Tables t, MemoTables memo) => ByTier(t, ArmChoices(t, memo));

        /// <summary>armSlotOf(inputs) (outfits.js:4155): 'own', 'none', or the key of the arm guard worn.</summary>
        public static string ArmSlotOf(Tables t, IOutfitInputs inputs)
        {
            if (inputs.Outfit?.BareArms == true) return "none";
            BodyOutfitKit from = inputs.Outfit?.Arms;
            return from != null && OutfitOf(t, from.Kind) != null ? ArmKey(t, from.Kind, from.Design ?? 0) : "own";
        }

        /// <summary>setArmSlot(inputs, key) (outfits.js:4162): the arm slot set to 'own', 'none' or an armChoices key; writes `outfit.arms`, `outfit.bareArms`.</summary>
        public static void SetArmSlot(Tables t, MemoTables memo, IOutfitInputs inputs, string key)
        {
            BodyOutfit outfit = EnsureOutfit(inputs);
            outfit.JsDelete("arms");
            outfit.JsDelete("bareArms");
            if (key == "none")
            {
                outfit.BareArms = true;
                outfit.SetKey("bareArms");
            }
            IReadOnlyList<SlotChoice> choices = ArmChoices(t, memo);
            for (int i = 0; i < choices.Count; i++)
            {
                if (choices[i].Key != key) continue;
                outfit.Arms = KitOf(choices[i]);
                outfit.SetKey("arms");
                return;
            }
        }

        /// <summary>
        /// armourTier(guard, { stuff = null } = {}) (outfits.js:4177): the tier of armour with these figures (`guard.cut`, `guard.deflects`) and stuff:
        /// 'none', 'cloth', 'light', 'mail', 'heavy' or 'plate'.
        /// </summary>
        public static string ArmourTier(OutfitGuard guard, string stuff = null)
        {
            double cut = guard?.Cut ?? 0;
            if (cut <= 0.05) return "none";
            if (stuff == "mail") return "mail";
            if (cut < 0.5) return "cloth";
            if (cut < 0.8) return "light";
            if (guard.Deflects == true && cut >= 0.95) return "plate";
            return "heavy";
        }
    }
}
