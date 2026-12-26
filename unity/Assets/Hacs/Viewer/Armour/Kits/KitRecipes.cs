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

        private static readonly string[]
            Curtain = { "helmet.nape", "helmet.lCheek", "helmet.rCheek" }, ClosedCurtain = { "helmet.nape", "helmet.lFold", "helmet.rFold" }, Skirts = { "skirt.lFront", "skirt.rFront", "skirt.lBack", "skirt.rBack", "skirt.lining" },
            Neckcloth = { "scarf", "scarf.ends" }, Wraps = { "lWrap", "rWrap" }, LegCloths = { "lLeg", "rLeg" }, Boots = { "lBoot", "rBoot" },
            Hat = { "helmet.kettle", "helmet.cloth" }, MingHat = { "helmet.kettle", "helmet.yong" }, LacquerHat = { "helmet.lacquer", "helmet.yong" }, HeadCloth = { "helmet.cloth" }, Robe = { "robe", "robe.sleeves" }, OchreCoat = { "coat.plain", "hem.plain", "lSleeve.plain", "rSleeve.plain" }, ShortCoat = { "coat.boxed", "hem.boxed", "lSleeve.boxed", "rSleeve.boxed" },
            DenseCoat = { "coat.dense", "lSleeve.dense", "rSleeve.dense" }, Belts = { "girdle", "strap" }, QingCut = { "collar", "coat.vest", "coat.border", "lBoard", "rBoard", "apron", "skirt.border" };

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
            { "MingEliteFoot", Either(MingHat, HeadCloth, new[] { "helmet.band" }, Curtain, DenseCoat, new[] { "waistband", "robe.collar", "robe.sleeves" }, Skirts, Wraps, LegCloths) },
            // (the coat's cloth in its palette range, the plain robe under it, the strap in madder; owner 12-23, 12-24)
            { "MingOfficer", new KitRecipe { File = Family, Cloth = true, Roles = new[] { "cloth", "top", "strap", "cloth*0.45" }, Parts = new[] { "helmet.bowl" }.Concat(Curtain).Concat(new[] { "helmet.plume", "helmet.pennant", "lShoulder", "rShoulder", "lArm", "rArm", "lHand", "rHand" })
                .Concat(Skirts).Concat(new[] { "gorget", "mirror", "belt", "sash" }).Concat(Boots).Concat(new[] { "coat", "sleeves" }).ToArray() } },
            { "GreenStandard", Of(new[] { "cloth", "top", "cloth2", "cloth2" }, Hat, Neckcloth, ShortCoat, Belts, new[] { "gear.pouch" }, Wraps, Robe, Boots) },
            { "BannerArmour", Of(QingRoles, new[] { "helmet.banner" }, ClosedCurtain, QingCut, new[] { "robe.sleeves" }, Skirts, Wraps, Boots) },
            { "Bayara", Of(QingRoles, new[] { "helmet.bayara" }, ClosedCurtain, QingCut, new[] { "lSleeve.long", "rSleeve.long", "mirror" }, Skirts, Boots) },
        };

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
