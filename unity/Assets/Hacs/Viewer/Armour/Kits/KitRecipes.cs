using System;
using System.Collections.Generic;
using System.Linq;

namespace Hacs.Viewer
{
    /// <summary>How much of a head's hair what is on it covers, the closest last: a band; a hat (hair shows from under its brim); a cap close over the crown to the nape; a hood or mail to the shoulders.</summary>
    public enum HeadCover : byte { None, Band, Hat, Cap, Hood }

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
        /// <summary>A harness: its steel and its borders in its wearer's own finish (the outfit's steel and decoration), not the file's.</summary>
        public bool Finished;
        /// <summary>How much lighter or darker than its dye a man's cloth may be: washed, weathered, new (<see cref="KitRecipes.Wear"/>).</summary>
        public float Weathered;
        /// <summary>How much brighter (linear) than his dye its first tint is worn (0: as dyed): lacing, narrow cords over dark lacquer, is lost in shade (<see cref="KitShelf.LiftOf"/>).</summary>
        public float Lift;

        /// <summary>What of the man the kit leaves as the game has it, though its file brings its own ("bottom", "feet", "head"): a raider's loincloth, his bare legs and feet, the cloth on his head.
        /// Where his legs are left, his arms are bare below a short sleeve too (<see cref="Bare"/>).</summary>
        public string[] Leaves;
        public bool Bare => Leaves != null && Array.IndexOf(Leaves, "bottom") >= 0;
        /// <summary>A woman may be fitted with it too: a harness closed all round, nothing of her own clothes seen under it.</summary>
        public bool Women;
        /// <summary>The kit whose limbs it has, "KnightGothic" or "KnightBascinet": what is hidden and drawn in under it, and its hands, are that one's (KitShelf.MadeAs). Null: by its name.</summary>
        public string As;
        /// <summary>One man's own, in his own arms or colours: no side's badge is sewn on it.</summary>
        public bool OneMans;

        public KitRecipe WithCloth() { Cloth = true; return this; }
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

        /// <summary>
        /// The Japanese of about 1550 to 1615 (the owner, 12-25: "also work on samurai gear from the reference images, same method"; Tools~/blender/assets/armour/samurailine/family.py). The tosei gusoku
        /// accepted on 12-23 is in it unchanged, part for part; the ashigaru's munition armour beside it.
        /// </summary>
        public const string Japan = "SamuraiFamily";

        private static readonly string[]
            Curtain = { "helmet.nape", "helmet.lCheek", "helmet.rCheek" }, ClosedCurtain = { "helmet.nape", "helmet.lFold", "helmet.rFold" }, Skirts = { "skirt.lFront", "skirt.rFront", "skirt.lBack", "skirt.rBack", "skirt.lining" },
            Neckcloth = { "scarf", "scarf.ends" }, Wraps = { "lWrap", "rWrap" }, LegCloths = { "lLeg", "rLeg" }, Boots = { "lBoot", "rBoot" },
            Hat = { "helmet.kettle", "helmet.cloth" }, MingHat = { "helmet.kettle", "helmet.yong" }, LacquerHat = { "helmet.lacquer", "helmet.yong" }, HeadCloth = { "helmet.cloth" }, Robe = { "robe", "robe.sleeves" }, OchreCoat = { "coat.plain", "hem.plain", "lSleeve.plain", "rSleeve.plain" }, ShortCoat = { "coat.boxed", "hem.boxed", "lSleeve.boxed", "rSleeve.boxed" },
            DenseCoat = { "coat.dense", "lSleeve.dense", "rSleeve.dense" }, Belts = { "girdle", "strap" }, QingCut = { "collar", "coat.vest", "coat.border", "lBoard", "rBoard", "apron", "skirt.border" };

        private static readonly string[]
            Legs = { "lHose", "rHose", "lShoe", "rShoe" }, LegsAndMore = { "lShoe", "rShoe", "lAnkleBoot", "rAnkleBoot", "lRoll", "rRoll", "lGarter", "rGarter", "lHose", "rHose" }, Quilted = { "quilt.collar", "lSleeve.quilt", "rSleeve.quilt" }, Under = { "quilt.collar", "lSleeve.under", "rSleeve.under" }, Kettle = { "helmet.kettle", "helmet.kettleLow", "helmet.hood", "helmet.coif" }, Sallet = { "helmet.sallet", "helmet.hood", "helmet.coif" }, SalletAndCap = { "helmet.sallet", "helmet.coif" }, KettleAndCape = { "helmet.kettle", "helmet.kettleLow", "helmet.coif" },
            Gear = { "purse", "knife", "belt", "hipBelt" }, Brigandine = { "brigandine", "brigandine.straps", "quilt.yoke", "quilt.hem" }, Jack = { "jack", "quilt.yoke" },
            Mail = { "mail.coat", "lMail.sleeve", "rMail.sleeve", "quilt.yoke" };

        /// <summary>A breast and back over the quilted coat.</summary>
        private static readonly string[] PlateOnQuilt = { "belt.low", "breast", "back", "fauld", "breast.straps", "quilt.laces", "quilt.skirt", "quilt.body", "quilt.collar" };

        /// <summary>His coat's cloth, his quilted coat's, leather, his hose.</summary>
        private static readonly string[] FootRoles = { "cloth", "top", "leather", "kit" };
        // (two kettle hats, the older one dark from the forge; a hood under it or a plain arming cap)
        private static readonly string[][] OnTheHead = { new[] { "helmet.kettle", "helmet.kettle", "helmet.kettleLow" } }, HoodOrCap = { new[] { "helmet.hood", "helmet.hood", "helmet.coif" } };
        // (low shoes or laced ankle boots; his hose as it is, rolled down to below the knee, or tied there with a strap; no breeches gathered at the knee: those are of the next century)
        private static readonly string[][] OnTheLegs = { new[] { "lShoe+rShoe", "lShoe+rShoe", "lAnkleBoot+rAnkleBoot" }, new[] { "", "", "lRoll+rRoll", "lGarter+rGarter" } };
        private static readonly string[][] AtTheBelt = { new[] { "purse", "knife", "purse+knife", "" }, new[] { "belt", "belt", "hipBelt" } };

        private static readonly string[] MingRoles = { "cloth", "top", "cloth2", "cloth*0.45" }, LacedRoles = { "cloth", "top", "cloth2", "lace" }, QingRoles = { "cloth", "top", "leather", "cloth2" };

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

        private static readonly string[] Great = { "do.oyoroi", "do.straps", "do.cords", "oyoroi.oFront", "oyoroi.oSideL", "oyoroi.oSideR", "oyoroi.oBack", "lGreatSode", "rGreatSode" };
        /// <summary>Those whose cards are known by the great armour (o-yoroi): under it the accepted harness's sleeves, guards, trousers and sandals.</summary>
        private static KitRecipe GreatArmour(params string[] helmet) => new KitRecipe
        {
            File = Japan, Roles = new[] { "lace", "top", "leather", "armor" }, Lift = 1.3f, Women = true,
            Parts = helmet.Concat(Great).Concat(new[] { "lHand", "rHand", "lThighGuard", "rThighGuard", "lArm", "rArm", "lLeg", "rLeg", "sash", "sleeves", "trousers", "lBoot", "rBoot" }).ToArray(),
        };

        /// <summary>The kits made on a woman's body: no man wears them.</summary>
        private static readonly HashSet<string> Womens = new HashSet<string> { "FugitiveDaughter" };

        /// <summary>Whether the kit sits on a man, or on a woman: the harnesses are made on a man's body, and a woman wears those closed all round (<see cref="KitRecipe.Women"/>) and the ones made on hers.</summary>
        public static bool Fits(string kit, bool woman) => Womens.Contains(kit) ? woman : !woman || All.TryGetValue(kit, out KitRecipe recipe) && recipe.Women;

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
                File = Japan, Roles = AshigaruRoles, Weathered = 0.14f, Lift = 3.2f,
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
            // ---- the Europeans
            { "KnightHarness", new KitRecipe { File = Euro, Finished = true, Roles = new[] { "top", "top", "corner", "armor" }, Most = 1.05, Parts = new[] { "helmet.k80.bowl", "helmet.k80.visor", "helmet.k80.nape", "helmet.k80.plume", "lHand.k80", "rHand.k80", "lK80.pauldron",
                "rK80.pauldron", "lK80.tasset", "rK80.tasset", "k80.lanceRest", "k80.bevor", "lK80.arm", "rK80.arm", "lK80.leg", "rK80.leg", "lK80.sabaton", "rK80.sabaton", "k80.fauld", "k80.belt", "k80.mail", "k80.breast", "k80.back", "k80.collar", "k80.doublet" } } },
            // (about 1510: the same harness under an armet and its gorget, a pleated skirt of plain cloth in place of hoops and tassets)
            { "KnightArmet", new KitRecipe { File = Euro, Finished = true, Roles = new[] { "cloth", "top", "corner", "armor" }, Most = 1.05, Parts = new[] { "helmet.k80.armet", "helmet.k80.armetVisor", "helmet.k80.plume", "k80.gorget", "lHand.k80", "rHand.k80", "lK80.pauldron",
                "rK80.pauldron", "k80.lanceRest", "lK80.arm", "rK80.arm", "lK80.leg", "rK80.leg", "lK80.sabaton", "rK80.sabaton", "k80.belt", "k80.breast", "k80.back", "k80.collar", "k80.doublet", "k80.base.plain" } } },
            { "KnightWhite", Finish(ManAtArms(new[] { "top", "top", "corner", "armor" }, "k00.breast", "k00.back", "k00.fauld")) },
            { "KnightCovered", ManAtArms(new[] { "cloth", "top", "corner", "armor" }, "k00.covered", "k00.covered.straps") },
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
            // (the brothers of the orders, 1187 to 1291: the flat-topped helm, mail to wrist and foot, the cross sewn on the surcoat; BrotherPale: the coat parted in two colours)
            { "Brother", Brother("surcoat.brother") },
            // (a knight of the Temple, in the white cloak the Rule gives to knights alone: it hangs from his shoulders on hinges of its own, over his seat and his horse)
            { "BrotherKnight", Brother("surcoat.brother", "cloak") },
            { "BrotherPale", Brother("surcoat.pale") },
            { "BrotherPlain", Brother("surcoat") },
            // (1500 to 1530, each under his own hat or helmet: the landsknecht in the common breastplate over slashed cloth; the Spaniard in it over a doublet with sleeves of mail, or in a padded
            // coat of cotton, escaupil)
            { "Landsknecht", OwnHead(new KitRecipe { File = Euro, Roles = new[] { "cloth", "cloth", "cloth2", "lace" }, Weathered = 0.10f, Most = 1.08,
                Parts = PlateOnQuilt.Concat(new[] { "lSleeve.slashed", "rSleeve.slashed", "lHose.slashed", "rHose.slashed", "lShoe", "rShoe" }).ToArray() }) },
            { "Conquistador", OwnHead(new KitRecipe { File = Euro, Roles = new[] { "top", "top", "leather", "kit" }, Weathered = 0.16f, Most = 1.08,
                Parts = PlateOnQuilt.Concat(new[] { "lMail.sleeve", "rMail.sleeve", "lSleeve.under", "rSleeve.under", "lHose", "rHose", "lAnkleBoot", "rAnkleBoot" }).ToArray() }) },
            { "Escaupil", OwnHead(new KitRecipe { File = Euro, Roles = FootRoles, Weathered = 0.16f,
                Parts = Jack.Concat(new[] { "jack.laces", "belt", "lAnkleBoot", "rAnkleBoot", "lHose", "rHose" }).Concat(Quilted).ToArray() }) },
            // (Joan: the white harness of her years with the covered breast in her crimson, her head bare)
            { "KnightMaid", Hers(new KitRecipe { File = Euro, Roles = new[] { "cloth", "top", "corner", "armor" }, Most = 1.10,
                Parts = new[] { "lHand.k00", "rHand.k00", "lK00.spaudler", "rK00.spaudler", "lK00.arm", "rK00.arm", "lK00.leg", "rK00.leg", "lK00.sabaton", "rK00.sabaton", "k00.covered", "k00.covered.straps", "mail.skirt", "k00.mail", "mail.collar", "k00.sleeves" } }) },
            // (the named generals of Europe in their arms, the owner's yes of 1 January: PARTS.md has the sources. From 1503 to 1525 under an armet, a pleated skirt in their arms for hoops and
            // tassets; of 1415 a coat of arms over the white harness, Henry with his crown; of 1351 Beaumanoir's billets; for Bemborough no arms are known. Bright steel, whatever their men's)
            { "GeneralCordoba", General1500("cordoba", false, "#d9a226", "#4a2f4f", "#4a2f4f", "#a81e22") },
            { "GeneralNemours", General1500("nemours", true, "#e2ded2", "#5a1f2c", "#c8262c", "#a81e22") },
            { "GeneralVilliers", General1500("order", true, "#a81e22", "#4a2f4f", "#c8262c", "#a81e22") },
            { "GeneralFrance", General1500("france", true, "#1f3f8f", "#22304f", "#c8262c", "#1f3f8f") },
            { "GeneralEngland", General1400(new[] { "#1f3f8f", "#3a2a22", "#2457c5", "#a81e22" }, new[] { "helmet.crown" }, "k00.breast", "k00.back", "k00.tabard.england") },
            { "GeneralAlbret", General1400(new[] { "#1f3f8f", "#3a2a22", "#c8262c", "#a81e22" }, new string[0], "k00.breast", "k00.back", "k00.tabard.albret") },
            { "GeneralBeaumanoir", OpenFaced(General1400(new[] { "#1f3f8f", "#3a2a22", "#1f3f8f", "#1f3f8f" }, new string[0], "k00.covered", "k00.covered.straps", "k00.billets")) },
            { "GeneralBemborough", OpenFaced(General1400(new[] { "#7c1f22", "#3a2a22", "#7c1f22", "#7c1f22" }, new string[0], "k00.covered", "k00.covered.straps")) },
            // ---- the Japanese
            { "AshigaruSpear", Ashigaru("helmet.jingasa", "gear.rations") },
            { "AshigaruGun", Ashigaru("helmet.jingasa", "gear.box", "gear.flask", "gear.match") },
            { "AshigaruBare", Ashigaru("hat.band", "gear.rations") },
            { "AshigaruBareGun", Ashigaru("hat.band", "gear.box", "gear.flask", "gear.match") },
            // (the samurai of 1575 to 1600 beside the accepted one: a ridged bowl and a do sewn in spaced lacing; a plain head-shaped bowl and a riveted do; a ridged bowl with antlers over the accepted do)
            // (the accepted one himself, 12-23: the pointed bowl with its crescent and white hair, the closely riveted do; his loose cloth simulated as it was)
            { "SamuraiTosei", Samurai("helmet.bowl", "helmet.crest", "helmet.plume", "helmet.nape", "helmet.mask", "cuirass").WithCloth() },
            { "SamuraiSuji", Samurai("helmet.suji", "helmet.neck", "helmet.crest.crescent", "helmet.mask", "do.nuinobe", "do.straps", "do.cords") },
            // (two of the owner's own, his yes of 1 January, each in his own colours: the Odachi Champion and the Christian Daimyo, russet under the pointed bowl with its white hair)
            { "OdachiChampion", His(Samurai("helmet.bowl", "helmet.plume", "helmet.nape", "helmet.mask", "cuirass"), "#1d2a4f", "#2a1f18", "#e9e3d2", "#6b4a32").WithCloth() },
            { "ChristianDaimyo", His(Samurai("helmet.bowl", "helmet.plume", "helmet.nape", "helmet.mask", "do.nuinobe", "do.straps", "do.cords"), "#1d2a4f", "#1c1d26", "#e9e3d2", "#5b3b2a").WithCloth() },
            { "SamuraiZunari", Samurai("helmet.zunari", "helmet.neck", "helmet.crest.sun", "helmet.mask", "do.okegawa", "do.straps", "do.cords") },
            // (the great armour: the mounted archer of the 12th century as he was, iron on his bow arm alone, in boots of fur; and the later cards' own, over a tosei's limbs)
            { "GreatArcher", new KitRecipe { File = Japan, Roles = new[] { "lace", "top", "leather", "armor" }, Lift = 1.3f,
                Parts = new[] { "helmet.hoshi", "helmet.wide", "helmet.crest.tall" }.Concat(Great).Concat(new[] { "robe", "lArm.plain", "rSleeve.cloth", "trousers", "sash", "lLeg", "rLeg", "lFur", "rFur" }).ToArray() } },
            { "GreatArmour", GreatArmour("helmet.hoshi", "helmet.wide", "helmet.crest.tall", "helmet.mask") },
            { "GreatArmourSun", GreatArmour("helmet.hoshi", "helmet.wide", "helmet.crest.sun") },
            // (the Brute of the iron club: the accepted harness in red lacquer, its crest off, his mask black, his helmet's hair grey)
            { "SamuraiOni", new KitRecipe { File = Japan, Roles = new[] { "lace", "top", "#7a766f", "armor" }, Lift = 1.6f,
                Parts = new[] { "helmet.bowl", "helmet.plume", "helmet.nape", "helmet.mask.black", "cuirass" }.Concat(Harness).ToArray() } },
            // (the warrior monk, photographs 04 and 05: a white cloth wound to the eyes and round the neck, a sleeveless robe open before over a laced do-maru, white sleeves, beads)
            { "WarriorMonk", new KitRecipe { File = Japan, Roles = new[] { "lace", "top", "#e4ddcc", "armor" }, Lift = 1.3f,
                Parts = new[] { "helmet.hood", "do.maru", "do.straps", "do.cords", "mantle", "mantle.mBack", "mantle.mSideL", "mantle.mSideR", "beads", "lSleeve.wide", "rSleeve.wide", "maru.front", "maru.lFront", "maru.rFront", "maru.lSide", "maru.rSide",
                    "lHand", "rHand", "lThighGuard", "rThighGuard", "lArm", "rArm", "lLeg", "rLeg", "sleeves", "trousers", "lBoot", "rBoot" } } },
            // (the wokou in a do-maru, 1540 to 1567: close laced, its own skirt, a short sleeve; sode on some, one iron hat among them)
            { "RaiderMaru", Raider(false) },
            { "RaiderMaruSode", Raider(false, "lShoulder", "rShoulder") },
            { "RaiderMaruHat", Raider(true, "helmet.jingasa") },
            { "SamuraiAntlers", Samurai("helmet.suji", "helmet.nape", "helmet.crest.antlers", "helmet.mask", "cuirass") },
        };

        private static KitRecipe Raider(bool hat, params string[] his) => new KitRecipe
        {
            File = Japan, Roles = AshigaruRoles, Weathered = 0.18f, Lift = 0.7f, Leaves = hat ? new[] { "bottom", "feet" } : new[] { "bottom", "feet", "head" },
            Parts = his.Concat(new[] { "do.maru", "do.straps", "do.cords", "maru.front", "maru.lFront", "maru.rFront", "maru.lSide", "maru.rSide", "maru.lBack", "maru.rBack", "robe", "sash.plain", "lSleeve.short", "rSleeve.short" }).ToArray(),
        };

        private static KitRecipe Brother(string coat, params string[] over) => new KitRecipe
        {
            File = Euro, Roles = new[] { "cloth", "top", "leather", "cloth2" }, Weathered = 0.08f,
            Parts = new[] { "helmet.great", "mail.cape", "belt.over", coat, "mail.coat", "quilt.yoke", "quilt.collar", "lMail.long", "rMail.long", "lMail.leg", "rMail.leg", "lShoe", "rShoe" }.Concat(over).ToArray(),
        };

        /// <summary>On his head what the game gives him, or nothing.</summary>
        private static KitRecipe OwnHead(KitRecipe recipe)
        {
            recipe.Leaves = new[] { "head" };
            return recipe;
        }

        private static KitRecipe Hers(KitRecipe recipe)
        {
            recipe.Women = true;
            return OwnHead(recipe);
        }

        private static KitRecipe His(KitRecipe recipe, params string[] colours)
        {
            recipe.Roles = colours;
            recipe.OneMans = true;
            return recipe;
        }

        private static KitRecipe General1500(string arms, bool plumed, params string[] colours) => His(new KitRecipe
        {
            File = Euro, Most = 1.05, As = "KnightGothic",
            Parts = new[] { "helmet.k80.armet", "helmet.k80.armetVisor" }.Concat(plumed ? new[] { "helmet.k80.plume" } : new string[0]).Concat(new[] { "k80.gorget", "lHand.k80", "rHand.k80", "lK80.pauldron", "rK80.pauldron", "k80.lanceRest", "lK80.arm", "rK80.arm", "lK80.leg", "rK80.leg",
                "lK80.sabaton", "rK80.sabaton", "k80.belt", "k80.breast", "k80.back", "k80.collar", "k80.doublet", "k80.base." + arms }).ToArray(),
        }, colours);

        private static KitRecipe General1400(string[] colours, string[] onHead, params string[] breast)
        {
            KitRecipe recipe = His(ManAtArms(colours, breast), colours);
            recipe.As = "KnightBascinet";
            recipe.Parts = onHead.Concat(recipe.Parts).ToArray();
            return recipe;
        }

        /// <summary>A bascinet without its pointed visor and its feather, the face open in the mail.</summary>
        private static KitRecipe OpenFaced(KitRecipe recipe)
        {
            recipe.Parts = recipe.Parts.Where(p => p != "helmet.k00.visor" && p != "helmet.k00.plume").ToArray();
            return recipe;
        }

        private static KitRecipe Finish(KitRecipe recipe)
        {
            recipe.Finished = true;
            return recipe;
        }

        private static KitRecipe LetOut(double most, KitRecipe recipe)
        {
            recipe.Most = most;
            return recipe;
        }

        /// <summary>The man-at-arms of about 1400 to 1415: the accepted bascinet knight's own helmet, limbs and mail, point for point, under another breast.</summary>
        private static KitRecipe ManAtArms(string[] roles, params string[] breast) => new KitRecipe
        {
            File = Euro, Roles = roles, Most = 1.10,
            Parts = new[] { "helmet.k00.bowl", "helmet.k00.visor", "helmet.k00.aventail", "helmet.k00.plume", "lHand.k00", "rHand.k00", "lK00.spaudler", "rK00.spaudler", "lK00.arm", "rK00.arm", "lK00.leg", "rK00.leg", "lK00.sabaton", "rK00.sabaton" }
                .Concat(breast).Concat(new[] { "mail.skirt", "k00.mail", "mail.collar", "k00.sleeves" }).ToArray(),
        };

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

        /// <summary>
        /// What the parts of a kit he wears cover of his head, the closest of them: the one place where a kit says so to the hair, whatever the kit. A part under "helmet."
        /// not named here is a hat or a helmet over the crown. <paramref name="off"/>: the parts this man goes without (<see cref="LeftOff"/>).
        /// </summary>
        public static HeadCover OnHead(IEnumerable<string> parts, string[] off = null)
        {
            var most = HeadCover.None;
            if (parts == null) return most;
            foreach (string part in parts)
            {
                if (off != null && (Array.IndexOf(off, part) >= 0 || Array.Exists(off, o => part.StartsWith(o + ".", StringComparison.Ordinal)))) continue;
                HeadCover cover = CoverOf(part);
                if (cover > most) most = cover;
            }
            return most;
        }

        /// <summary>Whether a part is a cap's or a hood's, close on the head (<see cref="HeadCap"/>).</summary>
        public static bool IsCap(string part) => CoverOf(part) >= HeadCover.Cap;

        private static HeadCover CoverOf(string part)
        {
            if (part == "hat.band" || part == "helmet.band") return HeadCover.Band;
            if (!part.StartsWith("helmet.", StringComparison.Ordinal)) return HeadCover.None;
            switch (part.Substring(part.LastIndexOf('.') + 1))
            {
                case "hood": case "mail": case "aventail": return HeadCover.Hood;
                case "linen": case "coif": return HeadCover.Cap;
                // (what hangs from a helmet or stands on it covers no hair of itself)
                case "plume": case "crest": case "pennant": case "mask": case "visor": case "nape": case "neck": case "lCheek": case "rCheek": case "lFold": case "rFold": return HeadCover.None;
                default: return part.StartsWith("helmet.mon.", StringComparison.Ordinal) || part.StartsWith("helmet.crest.", StringComparison.Ordinal) ? HeadCover.None : HeadCover.Hat;
            }
        }

        /// <summary>What a tint of his is multiplied by (1: as dyed); each of his garments its own.</summary>
        public static float Wear(KitRecipe recipe, string man, int tint) => recipe.Weathered == 0 ? 1f : 1f + recipe.Weathered * (Number(man, 7 + tint) % 2001 / 1000f - 1f);

        /// <summary>
        /// The palest cloth a common soldier of Europe wears: linen as it came from the loom, grey-buff, not bleached (his side's white, armythemes.json "White jacks", stood at Agincourt as the
        /// brightest thing in the picture). By how much each of red, green and blue of his dye (linear) is taken down; a dye darker than that is left alone.
        /// </summary>
        public static (float R, float G, float B) Unbleached(KitRecipe recipe, float r, float g, float b)
        {
            if (recipe.File != Euro || recipe.Weathered == 0) return (1f, 1f, 1f);
            float t = Math.Max(0f, Math.Min(1f, (Math.Min(r, Math.Min(g, b)) - 0.30f) / 0.25f));
            t = t * t * (3f - 2f * t);
            return (1f - 0.45f * t, 1f - 0.50f * t, 1f - 0.60f * t);
        }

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
