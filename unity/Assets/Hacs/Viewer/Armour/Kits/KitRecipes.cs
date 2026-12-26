using System.Collections.Generic;
using System.Linq;

namespace Hacs.Viewer
{
    /// <summary>What a man wears out of a family's file: its parts by name, and whose colours its four tints are (KitShelf.RolesOf; "cloth*0.45": that role's in a share of its light).</summary>
    public sealed class KitRecipe
    {
        public string File;
        public string[] Parts, Roles;
        /// <summary>Of these parts a man wears one alone, the first or, one man in three, the second (<see cref="KitRecipes.Second"/>); null: he wears all of his.</summary>
        public string[] Either;
        /// <summary>Its loose cloth simulated on the few men the player sees close (the elite's alone).</summary>
        public bool Cloth;
        /// <summary>What men of one outfit differ in: of each group a man has one ("" none of them, "purse+knife" both), by his name (<see cref="KitRecipes.LeftOff"/>). Small things that stop nothing: never armour.</summary>
        public string[][] One;
        /// <summary>How far it is let out for a stout man, over the body it was made on (0: as every kit, <see cref="KitWearer.GirthMost"/>): a harness of closed plates less than a coat.</summary>
        public double Most;
        /// <summary>How much lighter or darker than its dye a man's cloth may be: washed, weathered, new (<see cref="KitRecipes.Wear"/>).</summary>
        public float Weathered;
    }

    /// <summary>
    /// One wardrobe for the Ming and the Qing (the owner, 12-25: "pretty modularized, share some parts, and one update can be applied to multiple"): every part is made once, in
    /// BrigandineFamily.*.kit.bytes (Tools~/blender/assets/armour/mingline/family.py), and a man's armour is a list of them. Four tiers:
    /// <list type="bullet">
    /// <item>low, the garrison: a padded coat, no iron;</item>
    /// <item>middle, the Ming brigandine foot and the Green Standard: an iron hat and a brigandine to the hips (the musketeer's long, without sleeves);</item>
    /// <item>high, the Ming elite foot in the same iron hat and coat, close riveted, with the neck curtain (dunxiang) and the split skirts (qunjia) tied on; and the banners, in the Qing cut: a sleeveless
    /// jacket closed down the front, a winged board of its own on each shoulder, borders in the banner's second colour;</item>
    /// <item>top: the officer as he was, in iron arm guards; the Bayara in the Qing cut with brigandine sleeves.</item>
    /// </list>
    /// No UnityEngine here.
    /// </summary>
    public static class KitRecipes
    {
        public const string Family = "BrigandineFamily";
        /// <summary>
        /// The Europeans' (the owner, 12-25: "revamp the noble knight and european common soldier"; Tools~/blender/assets/armour/euroline/family.py), about 1190 to 1525. One quilted coat, one pair of hose
        /// and shoes, one belt under all of them; over it the poor man's jack, a brigandine, a mail coat, or a breast and back. The late 14th-century knight and the 1480 knight have files of their own.
        /// </summary>
        public const string Euro = "EuroFamily";

        private static readonly string[]
            Curtain = { "helmet.nape", "helmet.lCheek", "helmet.rCheek" }, ClosedCurtain = { "helmet.nape", "helmet.lFold", "helmet.rFold" }, Skirts = { "skirt.lFront", "skirt.rFront", "skirt.lBack", "skirt.rBack", "skirt.lining" },
            Neckcloth = { "scarf", "scarf.ends" }, Wraps = { "lWrap", "rWrap" }, LegCloths = { "lLeg", "rLeg" }, Boots = { "lBoot", "rBoot" },
            Hat = { "helmet.kettle", "helmet.cloth" }, MingHat = { "helmet.kettle", "helmet.yong" }, LacquerHat = { "helmet.lacquer", "helmet.yong" }, HeadCloth = { "helmet.cloth" }, Robe = { "robe", "robe.sleeves" }, OchreCoat = { "coat.plain", "hem.plain", "lSleeve.plain", "rSleeve.plain" }, ShortCoat = { "coat.boxed", "hem.boxed", "lSleeve.boxed", "rSleeve.boxed" },
            DenseCoat = { "coat.dense", "lSleeve.dense", "rSleeve.dense" }, Belts = { "girdle", "strap" }, QingCut = { "collar", "coat.vest", "coat.border", "lBoard", "rBoard", "apron", "skirt.border" };

        private static readonly string[]
            Legs = { "lHose", "rHose", "lShoe", "rShoe" }, LegsAndMore = { "lShoe", "rShoe", "lAnkleBoot", "rAnkleBoot", "lRoll", "rRoll", "lGarter", "rGarter", "lHose", "rHose" }, Quilted = { "quilt.collar", "lSleeve.quilt", "rSleeve.quilt" }, Under = { "quilt.collar", "lSleeve.under", "rSleeve.under" }, Kettle = { "helmet.kettle", "helmet.kettleLow", "helmet.hood", "helmet.coif" }, Sallet = { "helmet.sallet", "helmet.hood", "helmet.coif" }, SalletAndCap = { "helmet.sallet", "helmet.coif" }, KettleAndCape = { "helmet.kettle", "helmet.kettleLow", "helmet.coif" },
            Gear = { "purse", "knife", "belt", "hipBelt" }, Brigandine = { "brigandine", "brigandine.straps", "quilt.yoke", "quilt.hem" }, Jack = { "jack", "quilt.body" },
            Mail = { "mail.coat", "lMail.sleeve", "rMail.sleeve", "quilt.body" };

        /// <summary>His coat's cloth, his quilted coat's, leather, his hose.</summary>
        private static readonly string[] FootRoles = { "cloth", "top", "leather", "kit" };
        // (two kettle hats, the older one dark from the forge; a hood under it or a plain arming cap)
        private static readonly string[][] OnTheHead = { new[] { "helmet.kettle", "helmet.kettle", "helmet.kettleLow" } }, HoodOrCap = { new[] { "helmet.hood", "helmet.hood", "helmet.coif" } };
        // (low shoes or laced ankle boots; his hose as it is, rolled down to below the knee, or tied there with a strap; no breeches gathered at the knee: those are of the next century)
        private static readonly string[][] OnTheLegs = { new[] { "lShoe+rShoe", "lShoe+rShoe", "lAnkleBoot+rAnkleBoot" }, new[] { "", "", "lRoll+rRoll", "lGarter+rGarter" } };
        private static readonly string[][] AtTheBelt = { new[] { "purse", "knife", "purse+knife", "" }, new[] { "belt", "belt", "hipBelt" } };

        private static readonly string[] MingRoles = { "cloth", "top", "cloth2", "cloth*0.45" }, LacedRoles = { "cloth", "top", "cloth2", "lace" }, QingRoles = { "cloth", "top", "leather", "cloth2" };

        /// <summary>By the kit's name (KitShelf.Wearers).</summary>
        public static readonly Dictionary<string, KitRecipe> All = new Dictionary<string, KitRecipe>
        {
            // (every Ming soldier in iron wears the brimmed kettle hat, one in three of them red lacquered with a gold 勇; the pointed helmet is the elite's and the officers', the owner 12-25)
            { "MingGarrison", Of(MingRoles, new[] { "hat.wrap", "coat.padded", "hem.padded", "lSleeve.padded", "rSleeve.padded", "girdle", "gear.bag" }, Neckcloth, Robe, LegCloths) },
            // (the ochre coats of Qi Jiguang's men have their heads staggered, the indigo and the rest theirs in boxes: photographs 35 to 42)
            { "MingBrigandineOchre", Either(MingHat, HeadCloth, Neckcloth, OchreCoat, Belts, new[] { "patch", "gear.gourd", "gear.tally", "gear.bag" }, Wraps, Robe, LegCloths) },
            { "MingBrigandine", Either(MingHat, HeadCloth, Neckcloth, ShortCoat, Belts, new[] { "patch", "gear.gourd", "gear.tally", "gear.bag" }, Wraps, Robe, LegCloths) },
            { "MingMusketeer", Either(LacquerHat, HeadCloth, Neckcloth, new[] { "coat", "long.lFront", "long.rFront", "long.lBack", "long.rBack", "skirt.lining", "lGuard", "rGuard", "gear.pouch", "robe.sleeves" }, Belts, LegCloths) },
            // (iron lamellar, without sleeves, to the knee; its cord and bindings in the lacing's colour)
            { "MingLamellar", In(LacedRoles, Either(MingHat, HeadCloth, Neckcloth, new[] { "coat.lamellar", "lamellar.lFront", "lamellar.rFront", "lamellar.lBack", "lamellar.rBack", "skirt.lining", "robe.sleeves", "gear.bag" }, Belts, Wraps, LegCloths)) },
            { "MingEliteFoot", Either(MingHat, HeadCloth, Curtain, DenseCoat, new[] { "waistband", "robe.collar", "robe.sleeves" }, Skirts, Wraps, LegCloths) },
            // (the coat's cloth in its palette range, the plain robe under it, the strap in madder; owner 12-23, 12-24)
            { "MingOfficer", new KitRecipe { File = Family, Cloth = true, Roles = new[] { "cloth", "top", "strap", "cloth*0.45" }, Parts = new[] { "helmet.bowl" }.Concat(Curtain).Concat(new[] { "helmet.plume", "helmet.pennant", "lShoulder", "rShoulder", "lArm", "rArm", "lHand", "rHand" })
                .Concat(Skirts).Concat(new[] { "gorget", "mirror", "belt", "sash" }).Concat(Boots).Concat(new[] { "coat", "sleeves" }).ToArray() } },
            { "GreenStandard", Of(new[] { "cloth", "top", "cloth2", "cloth2" }, Hat, Neckcloth, ShortCoat, Belts, new[] { "gear.pouch" }, Wraps, Robe, Boots) },
            { "BannerArmour", Of(QingRoles, new[] { "helmet.banner" }, ClosedCurtain, QingCut, new[] { "robe.sleeves" }, Skirts, Wraps, Boots) },
            { "Bayara", Of(QingRoles, new[] { "helmet.bayara" }, ClosedCurtain, QingCut, new[] { "lSleeve.long", "rSleeve.long", "mirror" }, Skirts, Boots) },
            // ---- the Europeans
            { "FootBrigandine", Foot(Kettle, Gear, LegsAndMore, Brigandine, Quilted) },
            { "FootBrigandineSallet", Foot(Sallet, Gear, LegsAndMore, Brigandine, Quilted) },
            { "FootBreastplate", LetOut(1.08, Foot(SalletAndCap, LegsAndMore, new[] { "belt.low", "breast", "back", "fauld", "breast.straps", "quilt.laces", "quilt.skirt", "quilt.body" }, Quilted)) },   // (plate gives less than a coat: wider, a stout man's arms hung inside it)
            { "FootMail", Foot(Kettle, Gear, LegsAndMore, Mail, Under) },
            { "Foot1200", Foot(new[] { "helmet.nasal", "helmet.mail" }, new[] { "belt.over", "surcoat" }, Mail, Under, Legs) },
            { "Jack", Foot(Kettle, Gear, LegsAndMore, Jack, new[] { "jack.laces" }, Quilted) },
            { "JackSallet", Foot(Sallet, Gear, LegsAndMore, Jack, new[] { "brigandine.straps" }, Quilted) },
            { "JackBare", Foot(new[] { "helmet.linen" }, Gear, LegsAndMore, Jack, new[] { "jack.laces" }, Quilted) },
            // (the continental crossbowman's, its sleeve heads stuffed out: photographs 57, 59, 71; a third of the Gascons at Cerignola)
            { "JackPuffed", Foot(Sallet, Gear, Jack, new[] { "jack.laces", "quilt.collar", "lSleeve.puff", "rSleeve.puff" }, Legs) },
            { "JackMail", Foot(KettleAndCape, Gear, LegsAndMore, new[] { "mail.cape" }, Jack, new[] { "brigandine.straps" }, Quilted) },
            { "JackCape", Foot(KettleAndCape, Gear, LegsAndMore, new[] { "quilt.cape" }, Jack, new[] { "jack.laces" }, Quilted) },
        };

        private static KitRecipe LetOut(double most, KitRecipe recipe)
        {
            recipe.Most = most;
            return recipe;
        }

        private static KitRecipe Foot(params string[][] parts)
        {
            string[] all = parts.SelectMany(p => p).ToArray();
            var one = new List<string[]>();
            if (all.Contains("purse")) one.AddRange(AtTheBelt);
            if (all.Contains("helmet.kettleLow")) one.AddRange(OnTheHead);
            if (all.Contains("helmet.coif") && all.Contains("helmet.hood")) one.AddRange(HoodOrCap);
            if (all.Contains("lAnkleBoot")) one.AddRange(OnTheLegs);
            return new KitRecipe { File = Euro, Roles = FootRoles, Parts = all, One = one.Count > 0 ? one.ToArray() : null, Weathered = 0.16f };
        }

        /// <summary>The parts of his recipe a man of this name goes without; null for none.</summary>
        public static string[] LeftOff(KitRecipe recipe, string man)
        {
            if (recipe.One == null) return null;
            var off = new List<string>();
            for (int g = 0; g < recipe.One.Length; g++)
            {
                string[] group = recipe.One[g], his = group[(int)(Number(man, g) % (uint)group.Length)].Split('+');
                foreach (string part in group.SelectMany(c => c.Split('+')).Distinct()) if (part.Length > 0 && !his.Contains(part)) off.Add(part);
            }
            return off.Count == 0 ? null : off.ToArray();
        }

        /// <summary>What a tint of his is multiplied by (1: as dyed); each of his garments its own.</summary>
        public static float Wear(KitRecipe recipe, string man, int tint) => recipe.Weathered == 0 ? 1f : 1f + recipe.Weathered * (Number(man, 7 + tint) % 2001 / 1000f - 1f);

        /// <summary>How much of the field is on his legs, 0 to 1 (HacsKitSurf.hlsl KitMud): on a field of mud to the calf and beyond, elsewhere the road's; nobody the same. For kits whose cloth is worn at all.</summary>
        public static float Mud(KitRecipe recipe, string man, bool muddy)
        {
            if (recipe.Weathered == 0) return 0f;
            float his = Number(man, 23) % 1001 / 1000f;
            return muddy ? 0.75f + 0.25f * his : 0.18f + 0.30f * his;
        }

        /// <summary>A number from a man's name, the same every time.</summary>
        private static uint Number(string man, int salt)
        {
            uint h = 2166136261u ^ (uint)salt * 16777619u;
            foreach (char c in man ?? "") h = (h ^ c) * 16777619u;
            h ^= h >> 15;
            h *= 0x85ebca6bu;
            return h ^ h >> 13;
        }

        /// <summary>A Ming soldier's: the first two parts are his two hats, of which he wears one.</summary>
        private static KitRecipe Either(string[] hats, params string[][] parts)
        {
            KitRecipe recipe = Of(MingRoles, parts.Prepend(hats).ToArray());
            recipe.Either = hats;
            return recipe;
        }

        private static KitRecipe In(string[] roles, KitRecipe recipe)
        {
            recipe.Roles = roles;
            return recipe;
        }

        /// <summary>Whether the man of this number in his fight wears the second of his kit's two (<see cref="KitRecipe.Either"/>): one in three, mixed through a rank, the same man always.</summary>
        public static bool Second(int man) => Mixed(man) % 3 == 2;

        /// <summary>How dark his red lacquer is: 0 vermilion, 1 a deep red.</summary>
        public static float DarkRed(int man) => (Mixed(man) >> 8 & 3) * 0.33f;

        private static uint Mixed(int man)
        {
            uint h = unchecked((uint)man * 0x9E3779B1u);
            h ^= h >> 15;
            h = unchecked(h * 0x85EBCA6Bu);
            return h ^ h >> 13;
        }

        /// <summary>The part of his kit's two that a man goes without, or null.</summary>
        public static string Without(string kit, int man) => All.TryGetValue(kit, out KitRecipe recipe) && recipe.Either != null ? recipe.Either[Second(man) ? 0 : 1] : null;

        private static KitRecipe Of(string[] roles, params string[][] parts) => new KitRecipe { File = Family, Roles = roles, Parts = parts.SelectMany(p => p).ToArray() };
    }
}
