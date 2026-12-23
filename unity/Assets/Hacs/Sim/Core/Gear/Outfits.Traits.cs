// src/outfits.js:4192-4555 (slice C6b.2): the helm a kit has and the gaps it leaves, how a helmet is held and keeps the face, the layer worn under a
// kit, and gearTraits, the outfit's effect on the fighter. See Outfits.cs.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public static partial class Outfits
    {
        /// <summary>ownHelmet(spec, kind, design) (outfits.js:4192): the kit's own helm (its set's `helmet`, else HELMETS by its head), or NO_HELMET.</summary>
        private static HelmetSpec OwnHelmet(Tables t, MemoTables memo, OutfitSpec spec, string kind, double design) =>
            spec.Helmet ?? JsObj.At(t.Outfits.Helmets, JsObj.At(DesignsOf(t, kind), design)?.Head?.Kind) ?? memo.Outfits.NoHelmet;

        /// <summary>A gaps list's `?.includes?.('neck')`: a list's element, or a string's substring (`'all'.includes('neck')` is false).</summary>
        private static bool HasNeck(JsValue list) =>
            list.Object is string[] zones ? JsObj.Includes(zones, "neck") : list.Kind == JsKind.String && list.Text.Contains("neck");

        /// <summary>gapsWithHelm(gaps, helm) (outfits.js:4197): the kit's gaps with the throat's (mail, closed) the helm worn's; null where nothing is left.</summary>
        private static OutfitGaps GapsWithHelm(OutfitGaps gaps, HelmPiece helm)
        {
            OutfitGaps helmGaps = helm?.Spec.Gaps;
            JsValue Zones(string list)
            {
                JsValue own = ZonesOf(gaps, list);
                if (own.Kind == JsKind.String && own.Text == "all") return own;
                List<string> kept = Kept(own.Object as string[], zone => zone != "neck");
                if (HasNeck(ZonesOf(helmGaps, list))) kept.Add("neck");
                // (A new array each time, as the JS spread makes: .NET's List.ToArray hands every empty list one shared array.)
                var fresh = new string[kept.Count];
                kept.CopyTo(fresh);
                return JsValue.OfObject(fresh);
            }
            JsValue closed = Zones("closed");
            JsValue mail = Zones("mail");
            // (`!closed.length`: 'all' has three characters.)
            if (gaps == null && ((string[])closed.Object).Length == 0 && ((string[])mail.Object).Length == 0) return null;
            return WideOf(GapsWith(gaps, closed, mail, false, null), gaps, helmGaps, zone => zone == "neck");
        }

        /// <summary>
        /// The kit's gaps with its wide zones (`gaps.wide`, no plate there at all) after a slot changed: those of the slot's <paramref name="zones"/> are the piece's worn there, the rest the kit's own.
        /// The gaps themselves where neither has any.
        /// </summary>
        private static OutfitGaps WideOf(OutfitGaps made, OutfitGaps own, OutfitGaps piece, System.Predicate<string> zones)
        {
            if (own?.Wide == null && piece?.Wide == null) return made;
            var wide = new List<string>();
            if (own?.Wide != null) wide.AddRange(System.Array.FindAll(own.Wide, zone => !zones(zone)));
            if (piece?.Wide != null) wide.AddRange(System.Array.FindAll(piece.Wide, zones));
            return OutfitGaps.JsWith(made, ("wide", wide.ToArray()));
        }

        /// <summary>
        /// helmetHoldOf(spec, helmet, head) (outfits.js:4316): how what is on his head is held there ('open', 'half', 'enclosed'), or null for nothing a
        /// blow could knock off.
        /// </summary>
        private static string HelmetHoldOf(Tables t, OutfitSpec spec, HelmetSpec helmet, OutfitDesignHead head)
        {
            if (head == null || spec.HeadLocked == true || spec.Machine == true || !(helmet.Mass >= HelmSlotMinKg)) return null;
            string hold = helmet.Hold ?? JsObj.At(t.Outfits.Helmets, head.Kind)?.Hold ?? (JsObj.Truthy(helmet.Face) ? "enclosed" : "open");
            return hold == "open" && Truthy(head.Mask) ? "half" : hold;
        }

        /// <summary>helmetNameOf(inputs) (outfits.js:4323): the name of the helmet on his head (HELM_NAMES), else his kit's; null with none.</summary>
        public static string HelmetNameOf(Tables t, MemoTables memo, IOutfitInputs inputs)
        {
            OutfitWorn worn = OutfitOf(t, memo, inputs);
            OutfitDesignHead head = Must(worn.Look, "look").Head;
            if (head == null) return null;
            return JsObj.At(t.OutfitSets.HelmNames, HelmKey(head)) ?? WornHelm(t, memo, inputs)?.Spec.Label ?? worn.Spec.Label ?? "helmet";
        }

        /// <summary>helmFaceOf(inputs, spec, look) (outfits.js:4330): how his helmet keeps his face: 'closed', 'sealed', 'open', or 'bare'.</summary>
        private static string HelmFaceOf(Tables t, MemoTables memo, IOutfitInputs inputs, OutfitSpec spec, OutfitDesign look)
        {
            if (inputs.Outfit?.BareHead == true) return "bare";
            HelmPiece worn = WornHelm(t, memo, inputs);
            HelmetSpec helm = worn != null ? worn.Helmet : spec.Helmet ?? JsObj.At(t.Outfits.Helmets, look.Head?.Kind);
            if (helm == null || helm.Mass == 0) return "bare";
            if (JsObj.Truthy(helm.Face)) return helm.Face;
            return Truthy(look.Head?.Mask ?? JsValue.Undefined) ? "closed" : "open";
        }

        /// <summary>
        /// protectionIn(protection, region) (outfits.js:4383): what the kit keeps out at a region, as protectionAt would find it there: a region's
        /// guard, else the whole's figures (blunt, cut, pierce; null where the object lacks one).
        /// </summary>
        private static (double? Blunt, double? Cut, double? Pierce) ProtectionIn(OutfitProtection protection, string region)
        {
            OutfitGuard guard = JsObj.At(protection.Regions, region) ?? (region == "torso" ? null : JsObj.At(protection.Regions, "limb"));
            if (guard != null) return (guard.Blunt, guard.Cut, guard.Pierce);
            return (Figure(protection, "blunt", protection.Blunt), Figure(protection, "cut", protection.Cut), Figure(protection, "pierce", protection.Pierce));
        }

        /// <summary>
        /// layeredProtection(protection, layer) (outfits.js:4396): a kit's protection with a layer under it (UNDER_ARMOUR): each region it covers guarded
        /// by both in order (edge proofs and punctures summed, a blow's shares through multiplied). The protection itself for no layer.
        /// </summary>
        public static OutfitProtection LayeredProtection(Tables t, OutfitProtection protection, UnderArmourSpec layer)
        {
            if (layer == null) return protection;
            // (`protection.regions` of none: a TypeError.)
            Must(protection, "protection");
            double Through(double? outer, double under) => 1 - (1 - (outer ?? 0)) * (1 - under);
            double CutBoth(double? outer, double? under) => Weapons.CutOfEdgeProof(t, Weapons.EdgeProofOf(t, outer ?? 0) + Weapons.EdgeProofOf(t, under));
            double PierceBoth(double? outer, double? under) => Weapons.PierceOfPuncture(t, Weapons.PunctureOf(t, outer ?? 0) + Weapons.PunctureOf(t, under));
            var regions = new Guards(protection.Regions);
            for (int i = 0; i < layer.Covers.Length; i++)
            {
                string region = layer.Covers[i];
                (double? Blunt, double? Cut, double? Pierce) outer = ProtectionIn(protection, region);
                // (A layer may guard a region with a piece of its own: `regions`, the kikkō vest's mail kote.)
                OutfitGuard guard = JsObj.At(layer.Regions, region) ?? layer.Guard;
                OutfitGuard own = JsObj.At(protection.Regions, region);
                (string Key, object Value)[] figures =
                {
                    ("blunt", (double?)Through(outer.Blunt, guard.Blunt ?? double.NaN)), ("cut", (double?)CutBoth(outer.Cut, guard.Cut)),
                    ("pierce", (double?)PierceBoth(outer.Pierce, guard.Pierce)),
                };
                regions.Set(region, own != null ? OutfitGuard.JsWith(own, figures) : OutfitGuard.JsLiteral(figures));
            }
            OutfitProtectionBullet bullet = protection.Bullet;
            double torso = Through(Figure(bullet, "torso", bullet?.Torso ?? 0), layer.Bullet);
            OutfitProtectionBullet layered = bullet != null ? OutfitProtectionBullet.JsWith(bullet, ("torso", torso)) : OutfitProtectionBullet.JsLiteral(("torso", torso));
            return OutfitProtection.JsWith(protection, ("bullet", layered), ("regions", regions.ToMap()));
        }

        /// <summary>underArmourOf(inputs, spec = outfitOf(inputs).spec) (outfits.js:4412): the layer he wears under his kit, his own before the kit's, or null.</summary>
        public static UnderArmourSpec UnderArmourOf(Tables t, MemoTables memo, IOutfitInputs inputs) => UnderArmourOf(t, inputs, OutfitOf(t, memo, inputs).Spec);

        /// <summary>underArmourOf(inputs, spec) (outfits.js:4412) with the spec given.</summary>
        public static UnderArmourSpec UnderArmourOf(Tables t, IOutfitInputs inputs, OutfitSpec spec) =>
            JsObj.At(t.Outfits.UnderArmour, inputs.Outfit?.Under ?? Must(spec, "spec").Under);

        /// <summary>`{ ...protection.bullet, head }`.</summary>
        private static OutfitProtectionBullet BulletWithHead(OutfitProtectionBullet bullet, double head) =>
            bullet != null ? OutfitProtectionBullet.JsWith(bullet, ("head", head)) : OutfitProtectionBullet.JsLiteral(("head", head));

        /// <summary>`{ ...protection.regions, head }`.</summary>
        private static TableMap<OutfitGuard> RegionsWithHead(OutfitProtection protection, OutfitGuard head)
        {
            var regions = new Guards(protection.Regions);
            regions.Set("head", head);
            return regions.ToMap();
        }

        /// <summary>bareHeaded(protection) (outfits.js:4416): a kit's protection with nothing over the head.</summary>
        private static OutfitProtection BareHeaded(OutfitProtection protection) =>
            OutfitProtection.JsWith(protection, ("bullet", BulletWithHead(protection.Bullet, 0)), ("regions", RegionsWithHead(protection, GuardOf(0, 0, 0, false))));

        /// <summary>helmedBy(protection, helm) (outfits.js:4421): a kit's protection with another kit's helm over the head; the protection itself for none.</summary>
        private static OutfitProtection HelmedBy(OutfitProtection protection, HelmPiece helm)
        {
            if (helm == null) return protection;
            return OutfitProtection.JsWith(protection, ("bullet", BulletWithHead(protection.Bullet, helm.Bullet)), ("regions", RegionsWithHead(protection, helm.Guard)));
        }

        /// <summary>
        /// gearTraits(inputs) (outfits.js:4426): the outfit's effect on the fighter, resolved for his sex and his helmet and arm slots: movement, balance,
        /// heels, kick, gear weight, protection by kind of harm, covers, gaps, helmet, his weapons by slot, and the kit's other traits (a fresh
        /// object, the state's GearTraits: body.gear, which the step writes in place). Its `?? null`s are the class's nulls. With the arm slot
        /// changed, `cover.arms` is the piece's table (Cover.arms, ADDED in gen-shape: the arm piece's ArmTable itself); else the key is absent.
        /// </summary>
        public static GearTraits GearTraits(Tables t, Moves moves, MemoTables memo, IOutfitInputs inputs)
        {
            OutfitWorn worn = OutfitOf(t, memo, inputs);
            string kind = worn.Kind;
            double design = worn.Design;
            OutfitSpec spec = worn.Spec;
            OutfitDesign look = worn.Look;
            BodyOutfit outfit = inputs.Outfit;
            // The helmet slot: another kit's helm (wornHelm) or none (`bareHead`) in place of the kit's own; its weight, its gaps.
            HelmPiece helm = WornHelm(t, memo, inputs);
            bool bare = outfit?.BareHead == true;
            bool headChanged = bare || helm != null;
            double helmShift = headChanged ? ((bare ? 0 : helm.Helmet.Mass) - OwnHelmet(t, memo, spec, kind, design).Mass) / HelmSlotBodyKg : 0;
            // The arm slot: another kit's arm guard (armPieceOf) or none (`bareArms`) in place of the kit's own; its weight, figures, gaps.
            ArmPiece arms = ArmsChanged(t, memo, inputs, kind, design);
            double armShift = arms != null ? arms.ExtraMass - ArmPieceOf(t, memo, kind, design).ExtraMass : 0;
            bool female = inputs.Sex == "female";
            // His weapons by slot (loadout.js).
            ArmsBySlot weapons = Loadout.ResolveArms(t, moves, inputs.WithOutfitKind(kind));
            // (`spec.female ?? {}`: OutfitFemale has `kick` only; its `balance` is undefined.)
            OutfitFemale bySex = female ? spec.Female : null;
            // (`look.feet` of a design that is not there, a design index not whole: a TypeError.)
            Must(look, "look");
            OutfitDesignFeet feet = female && look.FemaleFeet != null ? look.FemaleFeet : look.Feet;
            OutfitDesignFeetHeels heels = feet?.Heels;
            UnderArmourSpec under = UnderArmourOf(t, inputs, spec);
            OutfitDesignHead headPiece = bare ? null : helm != null ? helm.Head : look.Head;
            HelmetSpec ownHelm = spec.Helmet ?? JsObj.At(t.Outfits.Helmets, look.Head?.Kind);
            MovementSpec movement = JsObj.At(t.Outfits.Movement, spec.Movement);

            var traits = new GearTraits();
            // (`...MOVEMENT[spec.movement]`: every kit's is one.)
            Must(movement, "MOVEMENT[" + spec.Movement + "]");
            traits.Foot = movement.Foot;
            traits.Accel = movement.Accel;
            traits.Swing = movement.Swing;
            // (A man's own `outfit.balance` before the kit's: a giant who swings a poleaxe and keeps his feet.)
            traits.Balance = (outfit?.Balance ?? spec.Balance ?? 1) * HeelFooting(t, heels);
            // Heels stand the body higher by this much (m).
            traits.HeelLift = HeelLift(heels, (inputs.HeightCm ?? 175) / 100);
            traits.Kick = (bySex != null ? Figure(bySex, "kick", bySex.Kick) : null) ?? spec.Kick ?? 1;
            // The kit's weight as a share of the body's; a man's own (`outfit.extraMass`) before the kit's; a layer under the kit added.
            traits.ExtraMass = outfit?.ExtraMass ?? Js.Max(0, (spec.ExtraMass ?? 0) + (under?.ExtraMass ?? 0) + helmShift + armShift);
            traits.CarriedShare = outfit?.CarriedShare ?? spec.CarriedShare ?? 0;
            // (In the kit's own metal: ARMOUR_METALS.)
            OutfitProtection ownProtection = OwnProtection(t, memo, spec);
            OutfitProtection headed = bare ? BareHeaded(ownProtection) : HelmedBy(ownProtection, WornHelm(t, memo, inputs));
            traits.Protection = LayeredProtection(t, arms != null ? ArmedBy(headed, arms) : headed, under);
            traits.Metal = spec.Metal ?? "iron";
            // The layer under his kit (UNDER_ARMOUR), or null.
            traits.Under = under;
            traits.Deflects = spec.Deflects == true;
            // What covers his hands (HAND_COVERS) and his feet (FOOT_COVERS): null where the harness carries on over them.
            traits.HandCover = arms != null ? arms.HandCover : HandCoverOf(t, spec);
            traits.FootCover = FootCoverOf(t, feet?.Kind ?? "bare");
            traits.Cover = new Cover
            {
                Armor = look.Armor?.Kind,
                Fists = arms != null ? arms.Fists : spec.Fists,
                Hands = arms != null ? arms.Hands : spec.Hands,
                Feet = feet?.Kind,
                Also = spec.CoverAlso.Kind == JsKind.Undefined ? JsValue.Null : spec.CoverAlso,
                // (The arm slot's piece: its upperArm and forearm pieces in place of the kit's, coverage.js; `...(arms ? { arms } : {})`.)
                Arms = arms?.Table,
                // (And the helmet he wears and its aventail: its neck guard wears as laced, mail or cloth, physics/armourwear.js.)
                Head = headPiece?.Kind,
                Aventail = headPiece?.Aventail,
            };
            // The helm bolted to the cuirass: the head moves only with the trunk, and he sees only ahead.
            traits.HeadLocked = spec.HeadLocked == true && !headChanged;
            traits.SkillFactor = spec.SkillFactor ?? 1;
            traits.Poise = outfit?.Poise ?? spec.Poise ?? 0;
            traits.Courage = outfit?.Courage ?? spec.Courage ?? 0;
            traits.Frenzy = (outfit?.Frenzy ?? spec.Frenzy) == true;
            traits.Machine = spec.Machine == true;
            traits.Drill = spec.Drill;
            traits.CutProof = spec.CutProof == true;
            traits.Fireproof = spec.Fireproof;
            double? sight = bare ? null : helm != null ? helm.Spec.Sight : spec.Sight;
            traits.Sight = sight;
            traits.Gaps = arms != null ? GapsWithArms(t, headChanged ? GapsWithHelm(spec.Gaps, helm) : spec.Gaps, arms) : headChanged ? GapsWithHelm(spec.Gaps, helm) : spec.Gaps;
            traits.HeadBulk = (helm != null ? helm.Spec.HeadBulk : bare ? 1 : spec.HeadBulk) ?? 1;
            traits.Helmet = bare ? memo.Outfits.NoHelmet : helm != null ? helm.Helmet : ownHelm ?? memo.Outfits.NoHelmet;
            traits.HelmetHold = bare ? null
                : helm != null ? HelmetHoldOf(t, helm.Spec, helm.Helmet, helm.Head)
                : HelmetHoldOf(t, spec, ownHelm ?? memo.Outfits.NoHelmet, look.Head);
            traits.Breastplate = spec.Breastplate ?? 0;
            traits.HelmFace = HelmFaceOf(t, memo, inputs, spec, look);
            // His second weapon (loadout.js slot 2); a kit loadout.js does not list keeps its own (`sidearm`) or the man's.
            traits.Sidearm = JsObj.At(t.Loadout.KitArms, kind) != null ? weapons.Second : inputs.Sidearm ?? spec.Sidearm;
            traits.Saddle = weapons.Third;
            // A man's own grenade and pistol (`null` for none) before the kit's.
            traits.Throwable = inputs.Throwable.Kind != JsKind.Undefined ? Throwable(inputs.Throwable) : spec.Throwable;
            // (A kit has no `pistol`: `spec.pistol ?? null` is null.)
            // (`inputs.pistol !== undefined ? inputs.pistol : null`: a weapon key or null; the census types gear.pistol a string.)
            traits.Pistol = inputs.Pistol.Kind == JsKind.String ? inputs.Pistol.Text : null;
            traits.Mounted = spec.Mounted;
            traits.Unarmed = spec.Unarmed == true;
            traits.Bolted = spec.Bolted == true;
            traits.Spare = spec.Spare;
            traits.Quiver = spec.Quiver;
            traits.EndlessAmmo = inputs.EndlessAmmo;
            OutfitDamageDealt dealt = OutfitDamageDealt.JsLiteral(("hand", 1.0), ("foot", (double?)1.0));
            traits.DamageDealt = spec.DamageDealt != null ? OutfitDamageDealt.JsSpread(dealt, spec.DamageDealt) : dealt;
            // A powered frame's motors, and the share of the kit's mass bolted rigidly to his limbs.
            traits.Assist = spec.Assist;
            traits.LimbsCarry = spec.LimbsCarry ?? 0;
            traits.FistBones = spec.FistBones ?? 1;
            return traits;
        }

        /// <summary>A man's own `throwable` as GearTraits holds it: a THROWABLES name, or null.</summary>
        private static string Throwable(JsValue own)
        {
            if (own.Kind == JsKind.Null) return null;
            if (own.Kind == JsKind.String) return own.Text;
            throw new System.InvalidOperationException("outfits.js gearTraits: inputs.throwable of kind " + own.Kind + " (GearTraits.throwable is a name)");
        }

        /// <summary>glovedFists(inputs) (outfits.js:4543): whether his fists are padded: his own choice (`gloves`, anything but false), else the outfit's.</summary>
        public static bool GlovedFists(Tables t, MemoTables memo, IOutfitInputs inputs)
        {
            JsValue gloves = inputs.Gloves;
            if (gloves.Kind != JsKind.Undefined) return !(gloves.Kind == JsKind.Bool && !gloves.Bool);
            return OutfitOf(t, memo, inputs).Spec.Fists == "gloved";
        }

        /// <summary>resolveColor(value, cornerHex) (outfits.js:4552): 'corner' becomes his side's colour; any other value is itself.</summary>
        public static string ResolveColor(string value, string cornerHex) => value == "corner" ? cornerHex : value;
    }
}
