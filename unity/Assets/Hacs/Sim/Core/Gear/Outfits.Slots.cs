// src/outfits.js:3845-4185 (slice C6b.2): the helmet slot (a kit's helm worn as a piece of its own), the cards of what a man wears, the arm slot
// (a kit's arm guard as a piece), and the armour tiers. See Outfits.cs.
using System;
using System.Collections.Generic;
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
        public TableRecord Head;
        public TableRecord Spec;
        public TableRecord Helmet;
        public JsRecord Guard;
        public double Bullet;
    }

    public static partial class Outfits
    {
        // ---- outfits.js:3845 the helmet slot -----------------------------------------------------------------------------------------------

        /// <summary>wornHelm(inputs) (outfits.js:3845): the helm of another kit worn over this one (`outfit.helm`), or null.</summary>
        private static HelmPiece WornHelm(Tables t, OutfitsMemo memo, IOutfitInputs inputs)
        {
            object from = JsObj.Val(inputs.Outfit, "helm");
            if (!JsObj.Truthy(from)) return null;
            TableRecord helm = from as TableRecord;
            string kind = JsObj.Str(helm, "kind");
            return OutfitOf(t, kind) != null ? HelmPieceOf(t, memo, kind, JsObj.Num(helm, "design") ?? 0) : null;
        }

        /// <summary>A fresh `{ ...NO_PROTECTION, ...spec.protection }` tempered in the spec's metal (outfits.js:3861, :4013, :4456).</summary>
        private static TableRecord OwnProtection(Tables t, OutfitsMemo memo, TableRecord spec) =>
            Tempered(t, JsRecord.Copy(memo.NoProtection).Spread(JsObj.Val(spec, "protection")), JsObj.Str(spec, "metal") ?? "iron", JsObj.Val(spec, "metalTo") as string[]);

        /// <summary>helmPiece(kind, design) (outfits.js:3854): a kit's helm as a piece worn on its own, or null for a design with no head piece.</summary>
        private static HelmPiece HelmPieceOf(Tables t, OutfitsMemo memo, string kind, double design)
        {
            OutfitDesign[] designs = DesignsOf(t, kind);
            double at = Js.Max(0, Js.Min(designs.Length - 1, design));
            OutfitDesignHead head = Must(JsObj.At(designs, at), "OUTFITS[" + kind + "].designs[" + Num(at) + "]").Head;
            if (head == null) return null;
            TableRecord spec = SetSpec(t, memo, kind, SetOfDesign(t, memo, kind, at).Key);
            // (In its own kit's metal, wherever it is worn: ARMOUR_METALS.)
            TableRecord protection = OwnProtection(t, memo, spec);
            // The head as its own kit guards it (physics.js kitGuardAt): the kit's whole and its `deflects`, under what its head region names.
            TableRecord region = JsObj.Rec(JsObj.Rec(protection, "regions"), "head");
            JsRecord guard = new JsRecord().Set("blunt", JsObj.Raw(protection, "blunt")).Set("cut", JsObj.Raw(protection, "cut"))
                .Set("pierce", JsObj.Raw(protection, "pierce")).Set("deflects", JsObj.Truthy(spec, "deflects"));
            if (region != null) guard.Spread(region);
            else if (!IsUndefined(JsObj.Raw(protection, "bites"))) guard.Set("bites", JsObj.Raw(protection, "bites"));
            return new HelmPiece
            {
                Kind = kind, Design = at, Head = head, Spec = spec,
                Helmet = JsObj.Rec(spec, "helmet") ?? (TableRecord)JsObj.At(t.Outfits.Helmets, head.Kind) ?? memo.NoHelmet,
                Guard = guard, Bullet = JsObj.Num(JsObj.Rec(protection, "bullet"), "head") ?? 0,
            };
        }

        /// <summary>helmKey(head) (outfits.js:3870): a head piece's key in HELM_NAMES: its kind, `:design` or `:style`, and '+mask' with a face mask.</summary>
        private static string HelmKey(TableRecord head)
        {
            object variant = JsObj.Val(head, "design") ?? JsObj.Val(head, "style");
            object kind = JsObj.Raw(head, "kind");
            return Template(kind) + (JsObj.Truthy(variant) ? ":" + Template(variant) : "") + (JsObj.Truthy(head, "mask") ? "+mask" : "");
        }

        /// <summary>A value in a template literal (`${x}`): strings as they are, numbers as Number::toString, undefined and null by name.</summary>
        private static string Template(object x)
        {
            switch (x)
            {
                case null: return "null";
                case JsUndefined _: return "undefined";
                case string s: return s;
                case double d: return Js.NumberToString(d);
                case bool b: return b ? "true" : "false";
                default: return "[object Object]";
            }
        }

        /// <summary>helmTier(piece) (outfits.js:3878): a helm's tier by its guard; a figure it leaves unnamed (not finite) its kit's whole.</summary>
        private static string HelmTier(OutfitsMemo memo, HelmPiece piece)
        {
            JsRecord whole = JsRecord.Copy(memo.NoProtection).Spread(JsObj.Val(piece.Spec, "protection"));
            object Figure(string kind)
            {
                object own = JsObj.Val(piece.Guard, kind);
                return own is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? own : JsObj.Raw(whole, kind);
            }
            JsRecord guard = new JsRecord().Set("blunt", Figure("blunt")).Set("cut", Figure("cut")).Set("pierce", Figure("pierce"))
                .Set("deflects", JsObj.Raw(piece.Guard, "deflects"));
            return ArmourTier(guard);
        }

        /// <summary>
        /// helmChoices() (outfits.js:3888): the helms the helmet slot offers, one of each, under the factions (the same array each call, memoised per
        /// world): `{ kind, design, key, name, faction, kg, tier }`. Not a helm bolted to its breastplate, nor a machine's head, nor one under 0.8 kg.
        /// </summary>
        public static SlotChoice[] HelmChoices(Tables t, OutfitsMemo memo)
        {
            if (memo.HelmChoiceList != null) return memo.HelmChoiceList;
            var seen = new OrderedSet<string>();
            var list = new List<SlotChoice>();
            PickableSet[] sets = PickableSets(t, memo);
            for (int i = 0; i < sets.Length; i++)
            {
                PickableSet each = sets[i];
                TableRecord spec = SetSpec(t, memo, each.Kind, each.Key);
                if (JsObj.Truthy(spec, "headLocked") || JsObj.Truthy(spec, "machine")) continue;
                HelmPiece piece = HelmPieceOf(t, memo, each.Kind, FirstDesignOf(t, memo, each.Kind, each.Key) ?? double.NaN);
                if (piece == null || JsObj.NaNum(piece.Helmet, "mass") < HelmSlotMinKg) continue;
                string key = HelmKey(piece.Head);
                if (seen.Contains(key)) continue;
                seen.Add(key);
                var choice = new SlotChoice();
                choice.Set("kind", each.Kind).Set("design", piece.Design).Set("key", key).Set("name", JsObj.At(t.OutfitSets.HelmNames, key) ?? each.Name)
                    .Set("faction", each.Faction).Set("kg", JsObj.Raw(piece.Helmet, "mass")).Set("tier", HelmTier(memo, piece));
                list.Add(choice);
            }
            memo.HelmChoiceList = list.ToArray();
            return memo.HelmChoiceList;
        }

        /// <summary>helmSlotOf(inputs) (outfits.js:3906): 'own', 'none' (bare-headed), or the key of the helm worn.</summary>
        public static string HelmSlotOf(Tables t, OutfitsMemo memo, IOutfitInputs inputs)
        {
            if (inputs.Outfit != null && inputs.Outfit.BareHead) return "none";
            HelmPiece helm = WornHelm(t, memo, inputs);
            return helm != null ? HelmKey(helm.Head) : "own";
        }

        /// <summary>`inputs.outfit ??= { kind: 'boxing', design: 0 }`.</summary>
        private static OutfitChoice EnsureOutfit(IOutfitInputs inputs)
        {
            if (inputs.Outfit == null)
            {
                var outfit = new OutfitChoice();
                outfit.Set("kind", "boxing").Set("design", 0.0);
                inputs.Outfit = outfit;
            }
            return inputs.Outfit;
        }

        /// <summary>setHelmSlot(inputs, key) (outfits.js:3913): the helmet slot set to 'own', 'none' or a helmChoices key; writes `outfit.helm`, `outfit.bareHead`.</summary>
        public static void SetHelmSlot(Tables t, OutfitsMemo memo, IOutfitInputs inputs, string key)
        {
            OutfitChoice outfit = EnsureOutfit(inputs);
            outfit.Delete("helm");
            outfit.Delete("bareHead");
            if (key == "none") outfit.Set("bareHead", true);
            SlotChoice[] choices = HelmChoices(t, memo);
            for (int i = 0; i < choices.Length; i++)
            {
                if (choices[i].Key != key) continue;
                outfit.Set("helm", OutfitChoice.KitRef(choices[i].Kind, choices[i].Design));
                return;
            }
        }

        /// <summary>helmCardOf(inputs) (outfits.js:3923): the helm a fighter has on as a card shows it, or null for his set's own.</summary>
        public static HelmCard HelmCardOf(Tables t, OutfitsMemo memo, IOutfitInputs inputs)
        {
            var card = new HelmCard();
            if (inputs.Outfit != null && inputs.Outfit.BareHead)
            {
                card.Set("name", "No helmet").Set("kg", 0.0).Set("face", "bare").Set("head", new JsRecord().Set("blunt", 0.0).Set("cut", 0.0).Set("pierce", 0.0));
                return card;
            }
            HelmPiece helm = WornHelm(t, memo, inputs);
            if (helm == null) return null;
            card.Set("name", (object)JsObj.At(t.OutfitSets.HelmNames, HelmKey(helm.Head)) ?? JsObj.Raw(helm.Spec, "label")).Set("kg", JsObj.Raw(helm.Helmet, "mass"))
                .Set("face", (object)JsObj.Str(helm.Helmet, "face") ?? (JsObj.Truthy(helm.Head, "mask") ? "closed" : "open")).Set("head", helm.Guard);
            return card;
        }

        /// <summary>wornCard(inputs, bodyKg = 75) (outfits.js:3931): the card of the kit a fighter has on, with his arm slot's piece and helm slot's helm.</summary>
        public static KitCard WornCard(Tables t, Moves moves, OutfitsMemo memo, IOutfitInputs inputs, double bodyKg = 75)
        {
            OutfitWorn worn = OutfitOf(t, memo, inputs);
            KitCard setOwn = SetCard(t, memo, worn.Kind, worn.SetKey, bodyKg);
            ArmPiece arms = ArmsChanged(t, memo, inputs, worn.Kind, worn.Design);
            KitCard card = arms != null ? ArmedCard(t, memo, setOwn, arms, ArmPieceOf(t, memo, worn.Kind, worn.Design), inputs, bodyKg) : setOwn;
            HelmCard helm = HelmCardOf(t, memo, inputs);
            if (helm == null) return card;
            var result = new KitCard();
            result.Spread(card);
            result.Set("helm", JsObj.Raw(helm, "name")).Set("head", JsObj.Raw(helm, "head")).Set("helmetKg", JsObj.Raw(helm, "kg")).Set("face", JsObj.Raw(helm, "face"))
                .Set("kg", Js.Max(0, card.Kg + helm.Kg - card.HelmetKg));
            return result;
        }

        /// <summary>armedCard(card, arms, own, inputs, bodyKg) (outfits.js:3943): a set's card with the arm slot's piece in place of its own.</summary>
        private static KitCard ArmedCard(Tables t, OutfitsMemo memo, KitCard card, ArmPiece arms, ArmPiece own, IOutfitInputs inputs, double bodyKg)
        {
            TableRecord regions = arms.Regions;
            TableRecord guard = Must(JsObj.Rec(regions, "UpperArm") ?? JsObj.Rec(regions, "rUpperArm") ?? JsObj.Rec(regions, "lUpperArm"), "the arm piece's upper arm");
            object name;
            if (ReferenceEquals(arms, NoArms(t, memo))) name = "No arm guard";
            else
            {
                KitSet found = null;
                KitSet[] sets = OutfitSets(t, memo, arms.Kind);
                for (int i = 0; i < sets.Length && found == null; i++) if (JsObj.Includes(sets[i].Designs, arms.Design)) found = sets[i];
                name = (object)found?.Name ?? JsObj.Raw(arms.Spec, "label");
            }
            var result = new KitCard();
            result.Spread(card);
            result.Set("arms", name).Set("armsSlot", ArmSlotOf(t, inputs))
                .Set("arm", new JsRecord().Set("blunt", JsObj.Num(guard, "blunt") ?? 0).Set("cut", JsObj.Num(guard, "cut") ?? 0).Set("pierce", JsObj.Num(guard, "pierce") ?? 0))
                .Set("kg", Js.Max(0, card.Kg + (arms.ExtraMass - own.ExtraMass) * bodyKg));
            return result;
        }

        // ---- outfits.js:3974 the arm slot ----------------------------------------------------------------------------------------------------

        /// <summary>ARM_SIDES[i] (outfits.js:3971): 'l', then 'r'.</summary>
        private static string Side(int i) => i == 0 ? "l" : "r";

        /// <summary>
        /// tableSide(kind, slot, side) (outfits.js:3974): the pieces of an armour kind's slot on a side, as a list (DataNode[]: each a piece of
        /// ARMOR_KINDS, or a slot's lone piece wrapped), or null.
        /// </summary>
        private static DataNode[] TableSide(DataNode kind, string slot, string side)
        {
            DataNode value = kind == null ? null : ArmourKinds.Prop(kind, slot);
            if (!ArmourKinds.Truthy(value)) return null;
            DataNode forSide = value.IsArray ? value : value.IsObject ? ArmourKinds.Prop(value, side) : null;
            if (!ArmourKinds.Truthy(forSide)) return null;
            if (forSide.IsArray && forSide.Count > 0 && forSide[0].IsArray)
            {
                var list = new DataNode[forSide.Count];
                for (int i = 0; i < list.Length; i++) list[i] = forSide[i];
                return list;
            }
            return new[] { forSide };
        }

        /// <summary>armsIntegral(spec, look) (outfits.js:3983): whether a kit's arms are of a piece with its body.</summary>
        private static bool ArmsIntegral(Tables t, TableRecord spec, OutfitDesign look)
        {
            string kind = look.Armor?.Kind;
            object coverAlso = JsObj.Val(spec, "coverAlso");
            if (JsObj.Truthy(spec, "machine") || (coverAlso as string) == "whole" || JsObj.Truthy(spec, "headLocked")) return true;
            // Arms the table does not draw: a harness drawn whole (coverage.js FULL), a kit whose own module draws them (`coverAlso`'s arms).
            if (JsObj.Truthy(kind) && t.LeafBody.ArmorKinds.Kind(kind) == null) return true;
            if (JsObj.Truthy(coverAlso) && coverAlso is TableRecord also && (JsObj.Truthy(also, "upperArm") || JsObj.Truthy(also, "forearm"))) return true;
            // Mail sleeves on a mail body: one garment, the hauberk's sleeves woven on.
            ArmourCover cover = Coverage.CoverageOf(t, kind, new CoverOptions { Fists = JsObj.Str(spec, "fists"), Hands = JsObj.Str(spec, "hands") });
            bool mailArms = false;
            for (int i = 0; i < cover.UpperArm.Count && !mailArms; i++) mailArms = cover.UpperArm[i].Material == "mail";
            for (int i = 0; i < cover.Forearm.Count && !mailArms; i++) mailArms = cover.Forearm[i].Material == "mail";
            if (!mailArms) return false;
            for (int i = 0; i < cover.Trunk.Count; i++) if (cover.Trunk[i].Material == "mail") return true;
            return false;
        }

        private static bool IsArmour(Tables t, string material) => JsObj.Includes(t.LeafBody.ArmourCover.Armour, material);

        private static List<CoverPiece> PiecesOf(ArmourCover cover, string name) => name == "upperArm" ? cover.UpperArm : cover.Forearm;

        /// <summary>`{ ...table }` of a table object of the leaf tables (COVERED_STUFF[stuff]): its keys and values in order.</summary>
        private static JsRecord CopyOf(TableObject o)
        {
            var copy = new JsRecord();
            string[] keys = o.Keys();
            for (int i = 0; i < keys.Length; i++)
            {
                object value = (object)o.Num(keys[i]) ?? (object)o.Str(keys[i]) ?? o.Bool(keys[i]);
                copy.Set(keys[i], value);
            }
            return copy;
        }

        /// <summary>
        /// armPieceOf(kind, design) (outfits.js:4001): a kit's arm guard as a piece, memoised per world by `kind/design` (the same object each time):
        /// its table, its figures at each arm part (in its own metal), hand cover, gaps of the elbow, weight, and tier.
        /// </summary>
        public static ArmPiece ArmPieceOf(Tables t, OutfitsMemo memo, string kind, double design)
        {
            string id = (kind ?? "undefined") + "/" + Num(design);
            if (memo.ArmPieces.TryGetValue(id, out ArmPiece known)) return known;
            OutfitDesign[] designs = DesignsOf(t, kind);
            double at = Js.Max(0, Js.Min(designs.Length - 1, design));
            OutfitDesign look = Must(JsObj.At(designs, at), "OUTFITS[" + kind + "].designs[" + Num(at) + "]");
            TableRecord spec = SetSpec(t, memo, kind, SetOfDesign(t, memo, kind, at).Key);
            string armorKind = look.Armor?.Kind;
            DataNode armour = t.LeafBody.ArmorKinds.Kind(armorKind);
            var table = new ArmTable
            {
                Sleeves = new ArmSleeves { UpperArm = armour == null ? null : ArmourKinds.Prop(armour, "upperArm"), Forearm = armour == null ? null : ArmourKinds.Prop(armour, "forearm") },
            };
            string[] slots = { "upperArm", "forearm" };
            for (int s = 0; s < slots.Length; s++)
            {
                var sides = new JsRecord();
                for (int i = 0; i < 2; i++) sides.Set(Side(i), TableSide(armour, slots[s], Side(i)));
                table.Set(slots[s], sides);
            }
            bool known2 = armour != null;
            string fists = JsObj.Str(spec, "fists"), hands = JsObj.Str(spec, "hands");
            var cover = new ArmourCover[2];
            for (int i = 0; i < 2; i++) cover[i] = Coverage.CoverageOf(t, armorKind, new CoverOptions { Fists = fists, Hands = hands, Side = Side(i), Arms = table.Sleeves });
            TableRecord protection = OwnProtection(t, memo, spec);
            JsRecord whole = new JsRecord().Set("blunt", JsObj.Raw(protection, "blunt")).Set("cut", JsObj.Raw(protection, "cut")).Set("pierce", JsObj.Raw(protection, "pierce"))
                .Set("deflects", JsObj.Truthy(JsObj.Val(protection, "deflects") ?? JsObj.Val(spec, "deflects")));
            TableRecord own = JsObj.Rec(protection, "regions") ?? new JsRecord();
            var trunkArmour = new List<CoverPiece>();
            for (int i = 0; i < cover[0].Trunk.Count; i++) if (IsArmour(t, cover[0].Trunk[i].Material)) trunkArmour.Add(cover[0].Trunk[i]);
            string main = trunkArmour.Count > 0 ? trunkArmour[trunkArmour.Count - 1].Material : "cloth";
            var regions = new JsRecord();
            var stuffs = new OrderedSet<string>();
            double covered = 0;
            for (int s = 0; s < 2; s++)
            {
                string side = Side(s);
                foreach (string part in new[] { "UpperArm", "Forearm" }) // js-for-of
                {
                    string name = part == "UpperArm" ? "upperArm" : "forearm";
                    TableRecord named = JsObj.Rec(own, side + part) ?? JsObj.Rec(own, part);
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
                    object figures = named ?? (stuff != null ? CopyOf(stuff).Set("deflects", false) : (object)JsObj.Rec(own, "limb") ?? whole);
                    regions.Set(side + part, JsRecord.Copy(figures));
                    // (Armour the table draws as cloth but the kit names as worn armour, proof against an edge: the gladiator's manica.)
                    bool worn = named != null && JsObj.Truthy(named, "worn") && (JsObj.Num(named, "cut") ?? 0) >= 0.5;
                    covered += Coverage.CoveredShare(t, cover[s], name, worn);
                }
                object hand = JsObj.Val(own, side + "Hand") ?? JsObj.Val(own, "Hand");
                if (JsObj.Truthy(hand)) regions.Set(side + "Hand", hand);
                else if (JsObj.Str(spec, "fists") == "gauntlet") regions.Set(side + "Hand", JsRecord.Copy(whole));
            }
            // (The same both sides: one sideless region, as kits name them, so a layer under the kit, layeredProtection, lies under it.)
            string[] parts = t.Outfits.ArmSlot.Parts;
            for (int p = 0; p < parts.Length; p++)
            {
                object l = JsObj.Val(regions, "l" + parts[p]), r = JsObj.Val(regions, "r" + parts[p]);
                if (JsObj.Truthy(l) && JsObj.Truthy(r) && JsObj.Json(l) == JsObj.Json(r))
                {
                    regions.Set(parts[p], l);
                    regions.Delete("l" + parts[p]);
                    regions.Delete("r" + parts[p]);
                }
            }
            HandCover handCover = HandCoverOf(t, spec);
            TableRecord gaps = JsObj.Rec(spec, "gaps");
            TableRecord best = null;
            for (int s = 0; s < 2; s++)
            {
                TableRecord upper = JsObj.Rec(regions, Side(s) + "UpperArm") ?? JsObj.Rec(regions, "UpperArm");
                TableRecord fore = JsObj.Rec(regions, Side(s) + "Forearm") ?? JsObj.Rec(regions, "Forearm");
                // ([...].reduce((a, b) => ((b.cut ?? 0) > (a.cut ?? 0) ? b : a)): the first is the start.
                best = best == null ? upper : (JsObj.Num(upper, "cut") ?? 0) > (JsObj.Num(best, "cut") ?? 0) ? upper : best;
                best = (JsObj.Num(fore, "cut") ?? 0) > (JsObj.Num(best, "cut") ?? 0) ? fore : best;
            }
            string onlyStuff = null;
            if (stuffs.Count == 1) foreach (string one in stuffs) onlyStuff = one; // js-for-of
            var piece = new ArmPiece();
            piece.Set("kind", kind).Set("design", at).Set("spec", spec).Set("table", table).Set("regions", regions).Set("handCover", handCover)
                .Set("fists", (object)fists ?? null).Set("hands", (object)hands ?? null)
                .Set("gaps", new JsRecord().Set("closed", Pick(t, JsObj.Val(gaps, "closed"))).Set("mail", Pick(t, JsObj.Val(gaps, "mail"))).Set("hung", JsObj.Val(gaps, "hung")))
                .Set("extraMass", (JsObj.Num(spec, "extraMass") ?? 0) * t.Outfits.ArmSlot.Share * (covered / 4))
                .Set("armour", known2 && covered > 0).Set("integral", ArmsIntegral(t, spec, look)).Set("coverKnown", known2)
                .Set("tier", covered > 0 ? ArmourTier(best, onlyStuff) : "none");
            memo.ArmPieces[id] = piece;
            return piece;
        }

        /// <summary>`HAND_COVERS[spec.hands ?? (spec.fists === 'gauntlet' ? 'gauntlet' : 'bare')] ?? null` (outfits.js:4046, :4465).</summary>
        private static HandCover HandCoverOf(Tables t, TableRecord spec) =>
            JsObj.At(t.Outfits.HandCovers, JsObj.Str(spec, "hands") ?? (JsObj.Str(spec, "fists") == "gauntlet" ? "gauntlet" : "bare"));

        /// <summary>`pick(list)` of armPieceOf (outfits.js:4047): ARM_SLOT.zones itself for 'all', else the list's zones that are the slot's (a new array).</summary>
        private static string[] Pick(Tables t, object list)
        {
            string[] zones = t.Outfits.ArmSlot.Zones;
            if ((list as string) == "all") return zones;
            var picked = new List<string>();
            if (list is string[] own) for (int i = 0; i < own.Length; i++) if (JsObj.Includes(zones, own[i])) picked.Add(own[i]);
            return picked.ToArray();
        }

        /// <summary>wornArms(inputs) (outfits.js:4063): the arm piece in a man's arm slot (`outfit.arms`), or null for his kit's own.</summary>
        private static ArmPiece WornArms(Tables t, OutfitsMemo memo, IOutfitInputs inputs)
        {
            object from = JsObj.Val(inputs.Outfit, "arms");
            if (!JsObj.Truthy(from)) return null;
            TableRecord arms = from as TableRecord;
            string kind = JsObj.Str(arms, "kind");
            return OutfitOf(t, kind) != null ? ArmPieceOf(t, memo, kind, JsObj.Num(arms, "design") ?? 0) : null;
        }

        /// <summary>outfits.js:4069 NO_ARMS: no arm guard, the arms bare but for what is under the kit (one object per world, made at first use).</summary>
        public static ArmPiece NoArms(Tables t, OutfitsMemo memo)
        {
            if (memo.NoArms != null) return memo.NoArms;
            var table = new ArmTable { Sleeves = new ArmSleeves() };
            table.Set("upperArm", new JsRecord().Set("l", null).Set("r", null)).Set("forearm", new JsRecord().Set("l", null).Set("r", null));
            var regions = new JsRecord();
            string[] parts = t.Outfits.ArmSlot.Parts;
            for (int s = 0; s < 2; s++)
                for (int p = 0; p < parts.Length; p++) regions.Set(Side(s) + parts[p], new JsRecord().Set("blunt", 0.0).Set("cut", 0.0).Set("pierce", 0.0).Set("deflects", false));
            var none = new ArmPiece();
            none.Set("table", table).Set("regions", regions).Set("handCover", t.Outfits.HandCovers["bare"]).Set("fists", null).Set("hands", null)
                .Set("gaps", new JsRecord().Set("closed", new string[0]).Set("mail", new string[0]).Set("hung", null))
                .Set("extraMass", 0.0).Set("armour", false).Set("tier", "none");
            memo.NoArms = none;
            return none;
        }

        /// <summary>armSlotOpen(kind, design) (outfits.js:4076): whether a kit's body may take another arm guard.</summary>
        public static bool ArmSlotOpen(Tables t, OutfitsMemo memo, string kind, double design)
        {
            ArmPiece piece = ArmPieceOf(t, memo, kind, design);
            return piece.CoverKnown && !piece.Integral;
        }

        /// <summary>armsChanged(inputs, kind, design) (outfits.js:4082): the piece in his arm slot as it bears on him: the piece, NO_ARMS, or null.</summary>
        private static ArmPiece ArmsChanged(Tables t, OutfitsMemo memo, IOutfitInputs inputs, string kind, double design)
        {
            OutfitChoice outfit = inputs.Outfit;
            if (!(outfit != null && outfit.BareArms) && !JsObj.Truthy(JsObj.Val(outfit, "arms"))) return null;
            if (!ArmSlotOpen(t, memo, kind, design)) return null;
            return outfit.BareArms ? NoArms(t, memo) : WornArms(t, memo, inputs);
        }

        /// <summary>armSlotPieces(inputs) (outfits.js:4089): `{ worn, own }` where the arm slot holds another piece or none, else null.</summary>
        public static ArmSlotPieces ArmSlotPiecesOf(Tables t, OutfitsMemo memo, IOutfitInputs inputs)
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
        private static TableRecord ArmedBy(TableRecord protection, ArmPiece arms)
        {
            var regions = new JsRecord();
            TableRecord own = JsObj.Rec(protection, "regions");
            if (own != null) for (int i = 0; i < own.Keys.Count; i++) if (!IsArmRegion(own.Keys[i])) regions.Set(own.Keys[i], JsObj.Raw(own, own.Keys[i]));
            TableRecord piece = arms.Regions;
            for (int i = 0; i < piece.Keys.Count; i++) regions.Set(piece.Keys[i], JsObj.Raw(piece, piece.Keys[i]));
            // (A hand the piece covers with a cover of its own, HAND_COVERS, is left to it; a hand it leaves bare, bare.)
            if (arms.HandCover == null && !JsObj.Truthy(piece, "lHand") && !JsObj.Truthy(piece, "Hand"))
                for (int s = 0; s < 2; s++) regions.Set(Side(s) + "Hand", new JsRecord().Set("blunt", 0.0).Set("cut", 0.0).Set("pierce", 0.0).Set("deflects", false));
            return JsRecord.Copy(protection).Set("regions", regions);
        }

        /// <summary>`(zones ?? []).filter(keep)` over a gaps list (a string list; a string's characters never pass a zone test: no table holds one).</summary>
        private static List<string> Kept(object zones, Func<string, bool> keep)
        {
            var kept = new List<string>();
            if (zones is string[] list) for (int i = 0; i < list.Length; i++) if (keep(list[i])) kept.Add(list[i]);
            return kept;
        }

        /// <summary>gapsWithArms(gaps, arms) (outfits.js:4105): the kit's gaps with the arm slot's piece's elbow and what hangs off the arm.</summary>
        private static TableRecord GapsWithArms(Tables t, TableRecord gaps, ArmPiece arms)
        {
            string[] zones = t.Outfits.ArmSlot.Zones;
            TableRecord armGaps = arms.Gaps;
            object Zones(string list)
            {
                if ((JsObj.Val(gaps, list) as string) == "all") return "all";
                List<string> kept = Kept(JsObj.Val(gaps, list), zone => !JsObj.Includes(zones, zone));
                if (JsObj.Val(armGaps, list) is string[] more) kept.AddRange(more);
                return kept.ToArray();
            }
            JsRecord result = JsRecord.Copy(gaps).Set("closed", Zones("closed")).Set("mail", Zones("mail"));
            object hung = JsObj.Val(armGaps, "hung");
            if (JsObj.Truthy(hung)) result.Set("hung", hung);
            else result.Delete("hung");
            return result;
        }

        /// <summary>
        /// armChoices() (outfits.js:4119): the arm guards the arm slot offers, one of each drawn alike (the same array each call, memoised per world):
        /// `{ kind, design, key, name, faction, kg, tier }`.
        /// </summary>
        public static SlotChoice[] ArmChoices(Tables t, OutfitsMemo memo)
        {
            if (memo.ArmChoiceList != null) return memo.ArmChoiceList;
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
                var choice = new SlotChoice();
                choice.Set("kind", each.Kind).Set("design", design).Set("key", key).Set("name", JsObj.At(t.OutfitSets.ArmNames, armorKind) ?? each.Name)
                    .Set("faction", each.Faction).Set("kg", piece.ExtraMass * HelmSlotBodyKg).Set("tier", piece.Tier);
                list.Add(choice);
            }
            memo.ArmChoiceList = list.ToArray();
            return memo.ArmChoiceList;
        }

        /// <summary>armKey(kind, design) (outfits.js:4140): `${armour kind}:${kit}` ('undefined:kit' for a design or an armour it lacks).</summary>
        private static string ArmKey(Tables t, string kind, double design)
        {
            string armorKind = JsObj.At(DesignsOf(t, kind), design)?.Armor?.Kind;
            return (armorKind ?? "undefined") + ":" + kind;
        }

        private static ChoicesOfTier[] ByTier(Tables t, SlotChoice[] choices)
        {
            var tiers = new List<ChoicesOfTier>();
            string[] names = t.Outfits.ArmourTiers;
            for (int i = 0; i < names.Length; i++)
            {
                var list = new List<SlotChoice>();
                for (int c = 0; c < choices.Length; c++) if (choices[c].Tier == names[i]) list.Add(choices[c]);
                if (list.Count > 0) tiers.Add(new ChoicesOfTier(names[i], list.ToArray()));
            }
            return tiers.ToArray();
        }

        /// <summary>helmChoicesByTier() (outfits.js:4145): the helms by tier, lightest first; tiers with none left out.</summary>
        public static ChoicesOfTier[] HelmChoicesByTier(Tables t, OutfitsMemo memo) => ByTier(t, HelmChoices(t, memo));

        /// <summary>armChoicesByTier() (outfits.js:4150): the arm guards by tier, lightest first; tiers with none left out.</summary>
        public static ChoicesOfTier[] ArmChoicesByTier(Tables t, OutfitsMemo memo) => ByTier(t, ArmChoices(t, memo));

        /// <summary>armSlotOf(inputs) (outfits.js:4155): 'own', 'none', or the key of the arm guard worn.</summary>
        public static string ArmSlotOf(Tables t, IOutfitInputs inputs)
        {
            if (inputs.Outfit != null && inputs.Outfit.BareArms) return "none";
            object from = JsObj.Val(inputs.Outfit, "arms");
            string kind = JsObj.Str(from as TableRecord, "kind");
            return JsObj.Truthy(from) && OutfitOf(t, kind) != null ? ArmKey(t, kind, JsObj.Num(from as TableRecord, "design") ?? 0) : "own";
        }

        /// <summary>setArmSlot(inputs, key) (outfits.js:4162): the arm slot set to 'own', 'none' or an armChoices key; writes `outfit.arms`, `outfit.bareArms`.</summary>
        public static void SetArmSlot(Tables t, OutfitsMemo memo, IOutfitInputs inputs, string key)
        {
            OutfitChoice outfit = EnsureOutfit(inputs);
            outfit.Delete("arms");
            outfit.Delete("bareArms");
            if (key == "none") outfit.Set("bareArms", true);
            SlotChoice[] choices = ArmChoices(t, memo);
            for (int i = 0; i < choices.Length; i++)
            {
                if (choices[i].Key != key) continue;
                outfit.Set("arms", OutfitChoice.KitRef(choices[i].Kind, choices[i].Design));
                return;
            }
        }

        /// <summary>
        /// armourTier(guard, { stuff = null } = {}) (outfits.js:4177): the tier of armour with these figures (`guard.cut`, `guard.deflects`) and stuff:
        /// 'none', 'cloth', 'light', 'mail', 'heavy' or 'plate'.
        /// </summary>
        public static string ArmourTier(TableRecord guard, string stuff = null)
        {
            double cut = JsObj.Num(guard, "cut") ?? 0;
            if (cut <= 0.05) return "none";
            if (stuff == "mail") return "mail";
            if (cut < 0.5) return "cloth";
            if (cut < 0.8) return "light";
            if (JsObj.Truthy(guard, "deflects") && cut >= 0.95) return "plate";
            return "heavy";
        }
    }
}
