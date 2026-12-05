// src/outfits.js:4192-4555 (slice C6b.2): the helm a kit has and the gaps it leaves, how a helmet is held and keeps the face, the layer worn under a
// kit, and gearTraits, the outfit's effect on the fighter. See Outfits.cs.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public static partial class Outfits
    {
        /// <summary>ownHelmet(spec, kind, design) (outfits.js:4192): the kit's own helm (its set's `helmet`, else HELMETS by its head), or NO_HELMET.</summary>
        private static TableRecord OwnHelmet(Tables t, OutfitsMemo memo, TableRecord spec, string kind, double design) =>
            JsObj.Rec(spec, "helmet") ?? (TableRecord)JsObj.At(t.Outfits.Helmets, JsObj.At(DesignsOf(t, kind), design)?.Head?.Kind) ?? memo.NoHelmet;

        /// <summary>A gaps list's `includes('neck')`: a list's element, or a string's substring (`'all'.includes('neck')` is false), as `?.includes?.()` reads either.</summary>
        private static bool HasNeck(object list) =>
            list is string[] zones ? JsObj.Includes(zones, "neck") : list is string text && text.Contains("neck");

        /// <summary>gapsWithHelm(gaps, helm) (outfits.js:4197): the kit's gaps with the throat's (mail, closed) the helm worn's; null where nothing is left.</summary>
        private static TableRecord GapsWithHelm(TableRecord gaps, HelmPiece helm)
        {
            TableRecord helmGaps = JsObj.Rec(helm?.Spec, "gaps");
            object Zones(string list)
            {
                if ((JsObj.Val(gaps, list) as string) == "all") return "all";
                List<string> kept = Kept(JsObj.Val(gaps, list), zone => zone != "neck");
                if (HasNeck(JsObj.Val(helmGaps, list))) kept.Add("neck");
                return kept.ToArray();
            }
            object closed = Zones("closed");
            object mail = Zones("mail");
            // (`!closed.length`: 'all' has three characters.)
            if (gaps == null && closed is string[] c && c.Length == 0 && mail is string[] m && m.Length == 0) return null;
            return JsRecord.Copy(gaps).Set("closed", closed).Set("mail", mail);
        }

        /// <summary>
        /// helmetHoldOf(spec, helmet, head) (outfits.js:4316): how what is on his head is held there ('open', 'half', 'enclosed'), or null for nothing a
        /// blow could knock off.
        /// </summary>
        private static string HelmetHoldOf(Tables t, TableRecord spec, TableRecord helmet, TableRecord head)
        {
            if (head == null || JsObj.Truthy(spec, "headLocked") || JsObj.Truthy(spec, "machine") || !(JsObj.NaNum(helmet, "mass") >= HelmSlotMinKg)) return null;
            string hold = JsObj.Str(helmet, "hold") ?? JsObj.At(t.Outfits.Helmets, JsObj.Str(head, "kind"))?.Hold ?? (JsObj.Truthy(helmet, "face") ? "enclosed" : "open");
            return hold == "open" && JsObj.Truthy(head, "mask") ? "half" : hold;
        }

        /// <summary>helmetNameOf(inputs) (outfits.js:4323): the name of the helmet on his head (HELM_NAMES), else his kit's; null with none.</summary>
        public static object HelmetNameOf(Tables t, OutfitsMemo memo, IOutfitInputs inputs)
        {
            OutfitWorn worn = OutfitOf(t, memo, inputs);
            TableRecord head = JsObj.Rec(Must(worn.Look, "look"), "head");
            if (head == null) return null;
            return (object)JsObj.At(t.OutfitSets.HelmNames, HelmKey(head)) ?? JsObj.Val(WornHelm(t, memo, inputs)?.Spec, "label") ?? JsObj.Val(worn.Spec, "label") ?? "helmet";
        }

        /// <summary>helmFaceOf(inputs, spec, look) (outfits.js:4330): how his helmet keeps his face: 'closed', 'sealed', 'open', or 'bare'.</summary>
        private static object HelmFaceOf(Tables t, OutfitsMemo memo, IOutfitInputs inputs, TableRecord spec, TableRecord look)
        {
            if (inputs.Outfit != null && inputs.Outfit.BareHead) return "bare";
            HelmPiece worn = WornHelm(t, memo, inputs);
            TableRecord head = JsObj.Rec(look, "head");
            TableRecord helm = worn != null ? worn.Helmet : JsObj.Rec(spec, "helmet") ?? JsObj.At(t.Outfits.Helmets, JsObj.Str(head, "kind"));
            if (helm == null || JsObj.Num(helm, "mass") == 0) return "bare";
            object face = JsObj.Val(helm, "face");
            if (JsObj.Truthy(face)) return face;
            return JsObj.Truthy(head, "mask") ? "closed" : "open";
        }

        /// <summary>protectionIn(protection, region) (outfits.js:4383): what the kit keeps out at a region, as protectionAt would find it there.</summary>
        private static TableRecord ProtectionIn(TableRecord protection, string region)
        {
            TableRecord regions = JsObj.Rec(protection, "regions");
            return JsObj.Rec(regions, region) ?? (region == "torso" ? null : JsObj.Rec(regions, "limb")) ?? protection;
        }

        /// <summary>
        /// layeredProtection(protection, layer) (outfits.js:4396): a kit's protection with a layer under it (UNDER_ARMOUR): each region it covers guarded
        /// by both in order (edge proofs and punctures summed, a blow's shares through multiplied). The protection itself for no layer.
        /// </summary>
        public static TableRecord LayeredProtection(Tables t, TableRecord protection, UnderArmourSpec layer)
        {
            if (layer == null) return protection;
            // (`protection.regions` of none: a TypeError.)
            Must(protection, "protection");
            double Through(double? outer, double under) => 1 - (1 - (outer ?? 0)) * (1 - under);
            double CutBoth(double? outer, double? under) => Weapons.CutOfEdgeProof(t, Weapons.EdgeProofOf(t, outer ?? 0) + Weapons.EdgeProofOf(t, under));
            double PierceBoth(double? outer, double? under) => Weapons.PierceOfPuncture(t, Weapons.PunctureOf(t, outer ?? 0) + Weapons.PunctureOf(t, under));
            TableRecord own = JsObj.Rec(protection, "regions");
            JsRecord regions = JsRecord.Copy(own);
            for (int i = 0; i < layer.Covers.Length; i++)
            {
                string region = layer.Covers[i];
                TableRecord outer = ProtectionIn(protection, region);
                // (A layer may guard a region with a piece of its own: `regions`, the kikkō vest's mail kote.)
                OutfitGuard guard = JsObj.At(layer.Regions, region) ?? layer.Guard;
                regions.Set(region, JsRecord.Copy(JsObj.Val(own, region))
                    .Set("blunt", Through(JsObj.Num(outer, "blunt"), guard.Blunt ?? double.NaN))
                    .Set("cut", CutBoth(JsObj.Num(outer, "cut"), guard.Cut))
                    .Set("pierce", PierceBoth(JsObj.Num(outer, "pierce"), guard.Pierce)));
            }
            TableRecord bullet = JsObj.Rec(protection, "bullet");
            return JsRecord.Copy(protection).Set("bullet", JsRecord.Copy(bullet).Set("torso", Through(JsObj.Num(bullet, "torso"), layer.Bullet))).Set("regions", regions);
        }

        /// <summary>underArmourOf(inputs, spec = outfitOf(inputs).spec) (outfits.js:4412): the layer he wears under his kit, his own before the kit's, or null.</summary>
        public static UnderArmourSpec UnderArmourOf(Tables t, OutfitsMemo memo, IOutfitInputs inputs) => UnderArmourOf(t, inputs, OutfitOf(t, memo, inputs).Spec);

        /// <summary>underArmourOf(inputs, spec) (outfits.js:4412) with the spec given.</summary>
        public static UnderArmourSpec UnderArmourOf(Tables t, IOutfitInputs inputs, TableRecord spec) =>
            JsObj.At(t.Outfits.UnderArmour, inputs.Outfit?.Under ?? JsObj.Str(Must(spec, "spec"), "under"));

        /// <summary>bareHeaded(protection) (outfits.js:4416): a kit's protection with nothing over the head.</summary>
        private static TableRecord BareHeaded(TableRecord protection) =>
            JsRecord.Copy(protection)
                .Set("bullet", JsRecord.Copy(JsObj.Val(protection, "bullet")).Set("head", 0.0))
                .Set("regions", JsRecord.Copy(JsObj.Val(protection, "regions")).Set("head", new JsRecord().Set("blunt", 0.0).Set("cut", 0.0).Set("pierce", 0.0).Set("deflects", false)));

        /// <summary>helmedBy(protection, helm) (outfits.js:4421): a kit's protection with another kit's helm over the head; the protection itself for none.</summary>
        private static TableRecord HelmedBy(TableRecord protection, HelmPiece helm)
        {
            if (helm == null) return protection;
            return JsRecord.Copy(protection)
                .Set("bullet", JsRecord.Copy(JsObj.Val(protection, "bullet")).Set("head", helm.Bullet))
                .Set("regions", JsRecord.Copy(JsObj.Val(protection, "regions")).Set("head", helm.Guard));
        }

        /// <summary>A JsValue as a JsRecord holds it (undefined as JsUndefined.Value).</summary>
        private static object Unwrapped(JsValue v) => v.Kind == JsKind.Undefined ? JsUndefined.Value : TableRead.Unwrap(v);

        /// <summary>
        /// gearTraits(inputs) (outfits.js:4426): the outfit's effect on the fighter, resolved for his sex and his helmet and arm slots: movement, balance,
        /// heels, kick, gear weight, protection by kind of harm, covers, gaps, helmet, his weapons by slot, and the kit's other traits (a fresh object).
        /// </summary>
        public static KitTraits GearTraits(Tables t, Moves moves, OutfitsMemo memo, IOutfitInputs inputs)
        {
            OutfitWorn worn = OutfitOf(t, memo, inputs);
            string kind = worn.Kind;
            double design = worn.Design;
            TableRecord spec = worn.Spec, look = worn.Look;
            OutfitChoice outfit = inputs.Outfit;
            // The helmet slot: another kit's helm (wornHelm) or none (`bareHead`) in place of the kit's own; its weight, its gaps.
            HelmPiece helm = WornHelm(t, memo, inputs);
            bool bare = outfit != null && outfit.BareHead;
            bool headChanged = bare || helm != null;
            double helmShift = headChanged ? ((bare ? 0 : JsObj.NaNum(helm.Helmet, "mass")) - JsObj.NaNum(OwnHelmet(t, memo, spec, kind, design), "mass")) / HelmSlotBodyKg : 0;
            // The arm slot: another kit's arm guard (armPieceOf) or none (`bareArms`) in place of the kit's own; its weight, figures, gaps.
            ArmPiece arms = ArmsChanged(t, memo, inputs, kind, design);
            double armShift = arms != null ? arms.ExtraMass - ArmPieceOf(t, memo, kind, design).ExtraMass : 0;
            bool female = inputs.Sex == "female";
            // His weapons by slot (loadout.js).
            ArmsBySlot weapons = Loadout.ResolveArms(t, moves, inputs.WithOutfitKind(kind));
            TableRecord bySex = female ? JsObj.Rec(spec, "female") ?? new JsRecord() : new JsRecord();
            // (`look.feet` of a design that is not there, a design index not whole: a TypeError.)
            Must(look, "look");
            object femaleFeet = female ? JsObj.Val(look, "femaleFeet") : null;
            TableRecord feet = (JsObj.Truthy(femaleFeet) ? femaleFeet : JsObj.Val(look, "feet")) as TableRecord;
            TableRecord heels = JsObj.Rec(feet, "heels");
            UnderArmourSpec under = UnderArmourOf(t, inputs, spec);
            TableRecord headPiece = bare ? null : helm != null ? helm.Head : JsObj.Rec(look, "head");
            TableRecord ownHelm = JsObj.Rec(spec, "helmet") ?? (TableRecord)JsObj.At(t.Outfits.Helmets, JsObj.Str(JsObj.Rec(look, "head"), "kind"));

            var traits = new KitTraits();
            traits.Spread(JsObj.At(t.Outfits.Movement, JsObj.Str(spec, "movement")));
            // (A man's own `outfit.balance` before the kit's: a giant who swings a poleaxe and keeps his feet.)
            traits.Set("balance", (JsObj.Num(outfit, "balance") ?? JsObj.Num(bySex, "balance") ?? JsObj.Num(spec, "balance") ?? 1) * HeelFooting(t, heels));
            // Heels stand the body higher by this much (m).
            traits.Set("heelLift", HeelLift(heels, (inputs.HeightCm ?? 175) / 100));
            traits.Set("kick", JsObj.Num(bySex, "kick") ?? JsObj.Num(spec, "kick") ?? 1);
            // The kit's weight as a share of the body's; a man's own (`outfit.extraMass`) before the kit's; a layer under the kit added.
            traits.Set("extraMass", (object)JsObj.Num(outfit, "extraMass")
                ?? Js.Max(0, (JsObj.Num(spec, "extraMass") ?? 0) + (under?.ExtraMass ?? 0) + helmShift + armShift));
            traits.Set("carriedShare", JsObj.Num(outfit, "carriedShare") ?? JsObj.Num(spec, "carriedShare") ?? 0);
            // (In the kit's own metal: ARMOUR_METALS.)
            TableRecord ownProtection = OwnProtection(t, memo, spec);
            TableRecord headed = bare ? BareHeaded(ownProtection) : HelmedBy(ownProtection, WornHelm(t, memo, inputs));
            traits.Set("protection", LayeredProtection(t, arms != null ? ArmedBy(headed, arms) : headed, under));
            traits.Set("metal", JsObj.Str(spec, "metal") ?? "iron");
            // The layer under his kit (UNDER_ARMOUR), or null.
            traits.Set("under", under);
            traits.Set("deflects", JsObj.Truthy(spec, "deflects"));
            // What covers his hands (HAND_COVERS) and his feet (FOOT_COVERS): null where the harness carries on over them.
            traits.Set("handCover", arms != null ? JsObj.Raw(arms, "handCover") : HandCoverOf(t, spec));
            traits.Set("footCover", FootCoverOf(t, JsObj.Str(feet, "kind") ?? "bare"));
            var cover = new JsRecord();
            cover.Set("armor", JsObj.Str(JsObj.Rec(look, "armor"), "kind"))
                .Set("fists", arms != null ? JsObj.Raw(arms, "fists") : JsObj.Val(spec, "fists"))
                .Set("hands", arms != null ? JsObj.Raw(arms, "hands") : JsObj.Val(spec, "hands"))
                .Set("feet", JsObj.Val(feet, "kind"))
                .Set("also", JsObj.Val(spec, "coverAlso"));
            // (The arm slot's piece: its upperArm and forearm pieces in place of the kit's, coverage.js.)
            if (arms != null) cover.Set("arms", JsObj.Raw(arms, "table"));
            // (And the helmet he wears and its aventail: its neck guard wears as laced, mail or cloth, physics/armourwear.js.)
            cover.Set("head", JsObj.Val(headPiece, "kind")).Set("aventail", JsObj.Val(headPiece, "aventail"));
            traits.Set("cover", cover);
            // The helm bolted to the cuirass: the head moves only with the trunk, and he sees only ahead.
            traits.Set("headLocked", JsObj.Truthy(spec, "headLocked") && !headChanged);
            traits.Set("skillFactor", JsObj.Num(spec, "skillFactor") ?? 1);
            traits.Set("poise", JsObj.Num(outfit, "poise") ?? JsObj.Num(spec, "poise") ?? 0);
            traits.Set("courage", JsObj.Num(outfit, "courage") ?? JsObj.Num(spec, "courage") ?? 0);
            traits.Set("frenzy", JsObj.Truthy(JsObj.Val(outfit, "frenzy") ?? JsObj.Val(spec, "frenzy")));
            traits.Set("machine", JsObj.Truthy(spec, "machine"));
            traits.Set("drill", JsObj.Val(spec, "drill"));
            traits.Set("cutProof", JsObj.Truthy(spec, "cutProof"));
            traits.Set("fireproof", JsObj.Val(spec, "fireproof"));
            traits.Set("sight", bare ? null : JsObj.Val(helm != null ? helm.Spec : spec, "sight"));
            TableRecord ownGaps = JsObj.Rec(spec, "gaps");
            TableRecord gaps = arms != null ? GapsWithArms(t, headChanged ? GapsWithHelm(ownGaps, helm) : ownGaps, arms) : headChanged ? GapsWithHelm(ownGaps, helm) : ownGaps;
            traits.Set("gaps", gaps);
            traits.Set("headBulk", (helm != null ? JsObj.Num(helm.Spec, "headBulk") : bare ? 1 : JsObj.Num(spec, "headBulk")) ?? 1);
            traits.Set("helmet", bare ? memo.NoHelmet : helm != null ? helm.Helmet : ownHelm ?? memo.NoHelmet);
            traits.Set("helmetHold", bare ? null
                : helm != null ? HelmetHoldOf(t, helm.Spec, helm.Helmet, helm.Head)
                : HelmetHoldOf(t, spec, ownHelm ?? memo.NoHelmet, JsObj.Rec(look, "head")));
            traits.Set("breastplate", JsObj.Num(spec, "breastplate") ?? 0);
            traits.Set("helmFace", HelmFaceOf(t, memo, inputs, spec, look));
            // His second weapon (loadout.js slot 2); a kit loadout.js does not list keeps its own (`sidearm`) or the man's.
            traits.Set("sidearm", JsObj.At(t.Loadout.KitArms, kind) != null ? weapons.Second : inputs.Sidearm ?? JsObj.Str(spec, "sidearm"));
            traits.Set("saddle", weapons.Third);
            // A man's own grenade and pistol (`null` for none) before the kit's.
            traits.Set("throwable", inputs.Throwable.Kind != JsKind.Undefined ? Unwrapped(inputs.Throwable) : JsObj.Val(spec, "throwable"));
            traits.Set("pistol", inputs.Pistol.Kind != JsKind.Undefined ? Unwrapped(inputs.Pistol) : JsObj.Val(spec, "pistol"));
            traits.Set("mounted", JsObj.Val(spec, "mounted"));
            traits.Set("unarmed", JsObj.Truthy(spec, "unarmed"));
            traits.Set("bolted", JsObj.Truthy(spec, "bolted"));
            traits.Set("spare", JsObj.Val(spec, "spare"));
            traits.Set("quiver", JsObj.Val(spec, "quiver"));
            traits.Set("endlessAmmo", inputs.EndlessAmmo);
            traits.Set("damageDealt", new JsRecord().Set("hand", 1.0).Set("foot", 1.0).Spread(JsObj.Val(spec, "damageDealt")));
            // A powered frame's motors, and the share of the kit's mass bolted rigidly to his limbs.
            traits.Set("assist", JsObj.Val(spec, "assist"));
            traits.Set("limbsCarry", JsObj.Num(spec, "limbsCarry") ?? 0);
            traits.Set("fistBones", JsObj.Num(spec, "fistBones") ?? 1);
            return traits;
        }

        /// <summary>glovedFists(inputs) (outfits.js:4543): whether his fists are padded: his own choice (`gloves`, anything but false), else the outfit's.</summary>
        public static bool GlovedFists(Tables t, OutfitsMemo memo, IOutfitInputs inputs)
        {
            JsValue gloves = inputs.Gloves;
            if (gloves.Kind != JsKind.Undefined) return !(gloves.Kind == JsKind.Bool && !gloves.Bool);
            return JsObj.Str(OutfitOf(t, memo, inputs).Spec, "fists") == "gloved";
        }

        /// <summary>resolveColor(value, cornerHex) (outfits.js:4552): 'corner' becomes his side's colour; any other value is itself.</summary>
        public static string ResolveColor(string value, string cornerHex) => value == "corner" ? cornerHex : value;
    }
}
