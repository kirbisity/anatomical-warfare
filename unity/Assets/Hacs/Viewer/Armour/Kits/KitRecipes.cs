using System.Collections.Generic;
using System.Linq;

namespace Hacs.Viewer
{
    /// <summary>What a man wears out of a family's file: its parts by name, and whose colours its four tints are (KitShelf.RolesOf; "cloth*0.45": that role's in a share of its light).</summary>
    public sealed class KitRecipe
    {
        public string File;
        public string[] Parts, Roles;
        /// <summary>Its loose cloth simulated on the few men the player sees close (the elite's alone).</summary>
        public bool Cloth;
    }

    /// <summary>
    /// One wardrobe for the Ming and the Qing (the owner, 12-25: "pretty modularized, share some parts, and one update can be applied to multiple"): every part is made once, in
    /// BrigandineFamily.*.kit.bytes (Tools~/blender/assets/armour/mingline/family.py), and a man's armour is a list of them. Four tiers:
    /// <list type="bullet">
    /// <item>low, the garrison: a padded coat, no iron;</item>
    /// <item>middle, the Ming brigandine foot and the Green Standard: an iron hat and a brigandine to the hips (the musketeer's long, without sleeves);</item>
    /// <item>high, the Ming elite foot and the banners: the same coat close riveted, the neck curtain (dunxiang) and the split skirts (qunjia) tied on;</item>
    /// <item>top: the officer as he was, in iron arm guards; the Bayara with shoulder boards and brigandine sleeves.</item>
    /// </list>
    /// No UnityEngine here.
    /// </summary>
    public static class KitRecipes
    {
        public const string Family = "BrigandineFamily";

        private static readonly string[]
            Curtain = { "helmet.nape", "helmet.lCheek", "helmet.rCheek" }, Skirts = { "skirt.lFront", "skirt.rFront", "skirt.lBack", "skirt.rBack", "skirt.lining" },
            Neckcloth = { "scarf", "scarf.ends" }, Wraps = { "lWrap", "rWrap" }, LegCloths = { "lLeg", "rLeg" }, Boots = { "lBoot", "rBoot" },
            Hat = { "helmet.kettle", "helmet.cloth" }, Robe = { "robe", "robe.sleeves" }, ShortCoat = { "coat.plain", "hem.plain", "lSleeve.plain", "rSleeve.plain" },
            DenseCoat = { "coat.dense", "lSleeve.dense", "rSleeve.dense" }, Belts = { "girdle", "strap" }, QingCut = { "collar", "coat.border", "apron", "waistband" };

        private static readonly string[] MingRoles = { "cloth", "top", "cloth2", "cloth*0.45" }, QingRoles = { "cloth", "top", "leather", "cloth2" };

        /// <summary>By the kit's name (KitShelf.Wearers).</summary>
        public static readonly Dictionary<string, KitRecipe> All = new Dictionary<string, KitRecipe>
        {
            { "MingGarrison", Of(MingRoles, new[] { "hat.wrap", "coat.padded", "hem.padded", "lSleeve.padded", "rSleeve.padded", "girdle", "gear.bag" }, Neckcloth, Robe, LegCloths) },
            { "MingBrigandine", Of(MingRoles, Hat, Neckcloth, ShortCoat, Belts, new[] { "patch", "gear.gourd", "gear.tally", "gear.bag" }, Wraps, Robe, LegCloths) },
            { "MingMusketeer", Of(MingRoles, new[] { "helmet.lacquer", "helmet.cloth" }, Neckcloth, new[] { "coat", "long.lFront", "long.rFront", "long.lBack", "long.rBack", "skirt.lining", "lGuard", "rGuard", "gear.pouch", "robe.sleeves" }, Belts, LegCloths) },
            { "MingEliteFoot", Of(MingRoles, new[] { "helmet.plumed" }, Curtain, DenseCoat, new[] { "waistband", "robe.sleeves" }, Skirts, Wraps, LegCloths) },
            // (the coat's cloth in its palette range, the plain robe under it, the strap in madder; owner 12-23, 12-24)
            { "MingOfficer", new KitRecipe { File = Family, Cloth = true, Roles = new[] { "cloth", "top", "strap", "cloth*0.45" }, Parts = new[] { "helmet.bowl" }.Concat(Curtain).Concat(new[] { "helmet.plume", "helmet.pennant", "lShoulder", "rShoulder", "lArm", "rArm", "lHand", "rHand" })
                .Concat(Skirts).Concat(new[] { "gorget", "mirror", "belt", "sash" }).Concat(Boots).Concat(new[] { "coat", "sleeves" }).ToArray() } },
            { "GreenStandard", Of(new[] { "cloth", "top", "cloth2", "cloth2" }, Hat, Neckcloth, ShortCoat, Belts, new[] { "gear.pouch" }, Wraps, Robe, Boots) },
            { "BannerArmour", Of(QingRoles, new[] { "helmet.banner" }, Curtain, QingCut, DenseCoat, new[] { "robe.sleeves" }, Skirts, Wraps, Boots) },
            { "Bayara", Of(QingRoles, new[] { "helmet.bayara" }, Curtain, QingCut, new[] { "lBoard", "rBoard", "coat.dense", "lSleeve.long", "rSleeve.long", "mirror", "robe.sleeves" }, Skirts, Boots) },
        };

        private static KitRecipe Of(string[] roles, params string[][] parts) => new KitRecipe { File = Family, Roles = roles, Parts = parts.SelectMany(p => p).ToArray() };
    }
}
