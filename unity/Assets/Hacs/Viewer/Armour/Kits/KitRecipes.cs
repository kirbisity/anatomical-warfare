using System;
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
        /// <summary>What men of one outfit differ in: of each group a man has one ("" none of them, "purse+knife" both), by his name (<see cref="KitRecipes.LeftOff"/>). Small things that stop nothing: never armour.</summary>
        public string[][] One;
        /// <summary>How far it is let out for a stout man, over the body it was made on (0: as every kit, <see cref="KitWearer.GirthMost"/>): a harness of closed plates less than a coat.</summary>
        public double Most;
        /// <summary>How much lighter or darker than its dye a man's cloth may be: washed, weathered, new (<see cref="KitRecipes.Wear"/>).</summary>
        public float Weathered;
        /// <summary>How much brighter (linear) than his dye its first tint is worn (0: as dyed): lacing, narrow cords over dark lacquer, is lost in shade (<see cref="KitShelf.LiftOf"/>).</summary>
        public float Lift;

        public KitRecipe WithCloth() { Cloth = true; return this; }
    }

    /// <summary>
    /// One wardrobe for the Ming and the Qing (the owner, 12-25: "pretty modularized, share some parts, and one update can be applied to multiple"): every part is made once, in
    /// BrigandineFamily.*.kit.bytes (Tools~/blender/assets/armour/mingline/family.py), and a man's armour is a list of them. Four tiers:
    /// <list type="bullet">
    /// <item>low, the garrison: a padded coat, no iron;</item>
    /// <item>middle, the Ming brigandine foot and the Green Standard: an iron hat and a brigandine to the hips (the musketeer's long, without sleeves);</item>
    /// <item>high, the Ming elite foot in the same coat close riveted, with the neck curtain (dunxiang) and the split skirts (qunjia) tied on; and the banners, in the Qing cut: a sleeveless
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

        /// <summary>
        /// The Japanese of about 1550 to 1615 (the owner, 12-25: "also work on samurai gear from the reference images, same method"; Tools~/blender/assets/armour/samurailine/family.py). The tosei gusoku
        /// accepted on 12-23 is in it unchanged, part for part; the ashigaru's munition armour beside it.
        /// </summary>
        public const string Japan = "SamuraiFamily";

        private static readonly string[]
            Curtain = { "helmet.nape", "helmet.lCheek", "helmet.rCheek" }, ClosedCurtain = { "helmet.nape", "helmet.lFold", "helmet.rFold" }, Skirts = { "skirt.lFront", "skirt.rFront", "skirt.lBack", "skirt.rBack", "skirt.lining" },
            Neckcloth = { "scarf", "scarf.ends" }, Wraps = { "lWrap", "rWrap" }, LegCloths = { "lLeg", "rLeg" }, Boots = { "lBoot", "rBoot" },
            Hat = { "helmet.kettle", "helmet.cloth" }, Robe = { "robe", "robe.sleeves" }, OchreCoat = { "coat.plain", "hem.plain", "lSleeve.plain", "rSleeve.plain" }, ShortCoat = { "coat.boxed", "hem.boxed", "lSleeve.boxed", "rSleeve.boxed" },
            DenseCoat = { "coat.dense", "lSleeve.dense", "rSleeve.dense" }, Belts = { "girdle", "strap" }, QingCut = { "collar", "coat.vest", "coat.border", "lBoard", "rBoard", "apron", "skirt.border" };

        private static readonly string[]
            Legs = { "lHose", "rHose", "lShoe", "rShoe" }, Quilted = { "quilt.collar", "lSleeve.quilt", "rSleeve.quilt" }, Kettle = { "helmet.kettle", "helmet.coif" }, Sallet = { "helmet.sallet", "helmet.coif" },
            Gear = { "purse", "knife", "belt", "hipBelt" }, Brigandine = { "brigandine", "brigandine.straps", "quilt.yoke", "quilt.hem" }, Jack = { "jack", "quilt.body" },
            Mail = { "mail.coat", "lMail.sleeve", "rMail.sleeve", "quilt.body" };

        /// <summary>His coat's cloth, his quilted coat's, leather, his hose.</summary>
        private static readonly string[] FootRoles = { "cloth", "top", "leather", "kit" };
        private static readonly string[][] AtTheBelt = { new[] { "purse", "knife", "purse+knife", "" }, new[] { "belt", "belt", "hipBelt" } };

        private static readonly string[] MingRoles = { "cloth", "top", "cloth2", "cloth*0.45" }, QingRoles = { "cloth", "top", "leather", "cloth2" };

        // ---- the Japanese
        private static readonly string[]
            Munition = { "do.okegawa", "do.straps", "do.cords", "tasset.front", "tasset.lFront", "tasset.rFront", "tasset.lSide", "tasset.rSide", "tasset.lBack", "tasset.rBack" },
            Lackey = { "robe", "sash.plain", "lArm.plain", "rArm.plain", "trousers.plain", "lGaiter", "rGaiter", "lSandal", "rSandal" };
        /// <summary>His lacing, his clothes, his sash and cords, his lord's lacquer.</summary>
        private static readonly string[] AshigaruRoles = { "lace", "top", "#cfc6ae", "armor" };

        /// <summary>What every samurai has under and round his do, whichever that is: the accepted harness's own (SamuraiTosei), 1590 to 1600.</summary>
        private static readonly string[] Harness =
        {
            "lHand", "rHand", "lShoulder", "rShoulder", "skirt.front", "skirt.lFront", "skirt.rFront", "skirt.lSide", "skirt.rSide", "skirt.lBack", "skirt.rBack", "lThighGuard", "rThighGuard", "lArm", "rArm", "lLeg", "rLeg",
            "sash", "sleeves", "trousers", "lBoot", "rBoot",
        };
        private static readonly string[] SamuraiRoles = { "lace", "top", "cloth2", "armor" };
        /// <summary>(as his own kit's lacing is lit, KitShelf.LiftOf)</summary>
        private static KitRecipe Samurai(params string[] his) => new KitRecipe { File = Japan, Roles = SamuraiRoles, Parts = his.Concat(Harness).ToArray(), Lift = 2.2f };

        /// <summary>A recipe on the accepted samurai's harness: its closed hands, and what is hidden of the man under it, are his.</summary>
        public static bool IsSamurai(string kit) => kit != null && All.TryGetValue(kit, out KitRecipe recipe) && recipe.File == Japan && Array.IndexOf(recipe.Parts, "sleeves") >= 0;

        /// <summary>A lord's marks, painted on the breast and on a hat: a man wears his side's alone (<see cref="MarksOff"/>).</summary>
        private static readonly string[] Marks = { "bishi", "disc", "ring", "leaves" };
        /// <summary>In their straw sandals: a bare foot, or for one man in four a dark sock.</summary>
        private static readonly string[] Feet = { "lBare", "rBare", "lSock", "rSock" };
        private const int FlagEvery = 8, SocksEvery = 4;

        private static KitRecipe Ashigaru(params string[] his)
        {
            bool hat = his.Contains("helmet.jingasa");
            return new KitRecipe
            {
                File = Japan, Roles = AshigaruRoles, Weathered = 0.14f, Lift = 1.6f,
                Parts = his.Append("sashimono").Concat(Feet).Concat(Marks.Select(m => "sashimono." + m)).Concat(Marks.Select(m => "mon." + m)).Concat(hat ? Marks.Select(m => "helmet.mon." + m) : new string[0]).Concat(Munition).Concat(Lackey).ToArray(),
            };
        }

        /// <summary>
        /// Of the marks, the back flag and the two kinds of feet in his recipe, those he has not: every mark but his side's (<paramref name="mark"/>: the crest its theme gives it, armythemes.json),
        /// the flag but on one man in eight and on who leads, or no one could see over the ranks before him. Null for a recipe without them.
        /// </summary>
        public static string[] MarksOff(KitRecipe recipe, string mark, string man, bool leads)
        {
            if (Array.IndexOf(recipe.Parts, "mon.bishi") < 0) return null;
            string his = mark == "disc" ? "disc" : mark == "hollyhock" ? "leaves" : mark == "prayer" ? "ring" : "bishi";
            bool flag = leads || Number(man, 40) % FlagEvery == 0;
            string other = Number(man, 41) % SocksEvery == 0 ? "Bare" : "Sock";
            return recipe.Parts.Where(p => p == "sashimono" ? !flag : p.StartsWith("sashimono.", StringComparison.Ordinal) ? !flag || !p.EndsWith("." + his, StringComparison.Ordinal) : Array.IndexOf(Feet, p) >= 0 ? p.EndsWith(other, StringComparison.Ordinal) : (p.StartsWith("mon.", StringComparison.Ordinal) || p.StartsWith("helmet.mon.", StringComparison.Ordinal)) && !p.EndsWith("." + his, StringComparison.Ordinal)).ToArray();
        }

        /// <summary>The recipe of a man with this fighting style: a gunner has his cartridge box, flask and match where a spearman has his rations.</summary>
        public static string Armed(string kit, string style) => style != "matchlock" ? kit : kit == "AshigaruSpear" ? "AshigaruGun" : kit == "AshigaruBare" ? "AshigaruBareGun" : kit;

        /// <summary>By the kit's name (KitShelf.Wearers).</summary>
        public static readonly Dictionary<string, KitRecipe> All = new Dictionary<string, KitRecipe>
        {
            { "MingGarrison", Of(MingRoles, new[] { "hat.wrap", "coat.padded", "hem.padded", "lSleeve.padded", "rSleeve.padded", "girdle", "gear.bag" }, Neckcloth, Robe, LegCloths) },
            // (the ochre coats of Qi Jiguang's men have their heads staggered, the indigo and the rest theirs in boxes: photographs 35 to 42)
            { "MingBrigandineOchre", Of(MingRoles, Hat, Neckcloth, OchreCoat, Belts, new[] { "patch", "gear.gourd", "gear.tally", "gear.bag" }, Wraps, Robe, LegCloths) },
            { "MingBrigandine", Of(MingRoles, Hat, Neckcloth, ShortCoat, Belts, new[] { "patch", "gear.gourd", "gear.tally", "gear.bag" }, Wraps, Robe, LegCloths) },
            { "MingMusketeer", Of(MingRoles, new[] { "helmet.lacquer", "helmet.cloth" }, Neckcloth, new[] { "coat", "long.lFront", "long.rFront", "long.lBack", "long.rBack", "skirt.lining", "lGuard", "rGuard", "gear.pouch", "robe.sleeves" }, Belts, LegCloths) },
            { "MingEliteFoot", Of(MingRoles, new[] { "helmet.plumed" }, Curtain, DenseCoat, new[] { "waistband", "robe.sleeves" }, Skirts, Wraps, LegCloths) },
            // (the coat's cloth in its palette range, the plain robe under it, the strap in madder; owner 12-23, 12-24)
            { "MingOfficer", new KitRecipe { File = Family, Cloth = true, Roles = new[] { "cloth", "top", "strap", "cloth*0.45" }, Parts = new[] { "helmet.bowl" }.Concat(Curtain).Concat(new[] { "helmet.plume", "helmet.pennant", "lShoulder", "rShoulder", "lArm", "rArm", "lHand", "rHand" })
                .Concat(Skirts).Concat(new[] { "gorget", "mirror", "belt", "sash" }).Concat(Boots).Concat(new[] { "coat", "sleeves" }).ToArray() } },
            { "GreenStandard", Of(new[] { "cloth", "top", "cloth2", "cloth2" }, Hat, Neckcloth, ShortCoat, Belts, new[] { "gear.pouch" }, Wraps, Robe, Boots) },
            { "BannerArmour", Of(QingRoles, new[] { "helmet.banner" }, ClosedCurtain, QingCut, new[] { "robe.sleeves" }, Skirts, Wraps, Boots) },
            { "Bayara", Of(QingRoles, new[] { "helmet.bayara" }, ClosedCurtain, QingCut, new[] { "lSleeve.long", "rSleeve.long", "mirror" }, Skirts, Boots) },
            // ---- the Europeans
            { "FootBrigandine", Foot(Kettle, Gear, Brigandine, Quilted, Legs) },
            { "FootBrigandineSallet", Foot(Sallet, Gear, Brigandine, Quilted, Legs) },
            { "FootBreastplate", Foot(Sallet, new[] { "belt.low", "breast", "back", "fauld", "breast.straps", "quilt.laces", "quilt.skirt", "quilt.body" }, Quilted, Legs) },
            { "FootMail", Foot(Kettle, Gear, Mail, Quilted, Legs) },
            { "Foot1200", Foot(new[] { "helmet.nasal", "helmet.mail" }, new[] { "belt.over", "surcoat" }, Mail, Quilted, Legs) },
            { "Jack", Foot(Kettle, Gear, Jack, new[] { "jack.laces" }, Quilted, Legs) },
            { "JackSallet", Foot(Sallet, Gear, Jack, new[] { "brigandine.straps" }, Quilted, Legs) },
            { "JackBare", Foot(new[] { "helmet.linen" }, Gear, Jack, new[] { "jack.laces" }, Quilted, Legs) },
            // (the continental crossbowman's, its sleeve heads stuffed out: photographs 57, 59, 71; a third of the Gascons at Cerignola)
            { "JackPuffed", Foot(Sallet, Gear, Jack, new[] { "jack.laces", "quilt.collar", "lSleeve.puff", "rSleeve.puff" }, Legs) },
            { "JackCape", Foot(Kettle, Gear, new[] { "quilt.cape" }, Jack, new[] { "jack.laces" }, Quilted, Legs) },
            // ---- the Japanese
            { "AshigaruSpear", Ashigaru("helmet.jingasa", "gear.rations") },
            { "AshigaruGun", Ashigaru("helmet.jingasa", "gear.box", "gear.flask", "gear.match") },
            { "AshigaruBare", Ashigaru("hat.band", "gear.rations") },
            { "AshigaruBareGun", Ashigaru("hat.band", "gear.box", "gear.flask", "gear.match") },
            // (the samurai of 1575 to 1600 beside the accepted one: a ridged bowl and a do sewn in spaced lacing; a plain head-shaped bowl and a riveted do; a ridged bowl with antlers over the accepted do)
            // (the accepted one himself, 12-23: the pointed bowl with its crescent and white hair, the closely riveted do; his loose cloth simulated as it was)
            { "SamuraiTosei", Samurai("helmet.bowl", "helmet.crest", "helmet.plume", "helmet.nape", "helmet.mask", "cuirass").WithCloth() },
            { "SamuraiSuji", Samurai("helmet.suji", "helmet.neck", "helmet.crest.crescent", "helmet.mask", "do.nuinobe", "do.straps", "do.cords") },
            { "SamuraiZunari", Samurai("helmet.zunari", "helmet.neck", "helmet.crest.sun", "helmet.mask", "do.okegawa", "do.straps", "do.cords") },
            { "SamuraiAntlers", Samurai("helmet.suji", "helmet.nape", "helmet.crest.antlers", "helmet.mask", "cuirass") },
        };

        private static KitRecipe Foot(params string[][] parts)
        {
            string[] all = parts.SelectMany(p => p).ToArray();
            return new KitRecipe { File = Euro, Roles = FootRoles, Parts = all, One = all.Contains("purse") ? AtTheBelt : null, Weathered = 0.16f };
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

        /// <summary>A number from a man's name, the same every time.</summary>
        private static uint Number(string man, int salt)
        {
            uint h = 2166136261u ^ (uint)salt * 16777619u;
            foreach (char c in man ?? "") h = (h ^ c) * 16777619u;
            h ^= h >> 15;
            h *= 0x85ebca6bu;
            return h ^ h >> 13;
        }

        private static KitRecipe Of(string[] roles, params string[][] parts) => new KitRecipe { File = Family, Roles = roles, Parts = parts.SelectMany(p => p).ToArray() };
    }
}
