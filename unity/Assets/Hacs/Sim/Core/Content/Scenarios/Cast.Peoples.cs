// src/cast.js (slice B6a), line for line: the makers of the ancient and medieval battles, the Opium War, Pavia and Otumba, Hattin, the
// Thirty and Malta, and the Order of the Plumb Line (cast.js:809-1154), each in the source's order of draws.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed partial class CastMakers
    {
        /// <summary>A look's choices to draw from (cast.js:809 ancientMan's `look`): each key's choices, in order.</summary>
        private static (string Key, string[] Choices)[] LookChoices(DataNode look)
        {
            var choices = new List<(string, string[])>();
            foreach (KeyValuePair<string, DataNode> member in look.Members) choices.Add((member.Key, Strings(member.Value))); // js-for-of (a table's object)
            return choices.ToArray();
        }

        /// <summary>
        /// cast.js:809 ancientMan(random, base, names, kind, style, build, { mounted, look }): `base` varied, a name from `names` (or a first and
        /// a second), in his kit, at his people's build, his looks drawn from `look`'s choices.
        /// </summary>
        private BodyInputs AncientMan(Rng random, BodyInputs basis, string[][] names, string kind, string style, CastBuild build, bool mounted, (string Key, string[] Choices)[] look)
        {
            BodyInputs man = VaryCharacter(basis, random, "male");
            string name = names.Length == 2 ? PickOne(names[0], random) + " " + PickOne(names[1], random) : PickOne(names[0], random);
            var drawn = new (string Key, object Value)[look.Length];
            for (int i = 0; i < look.Length; i++) drawn[i] = (look[i].Key, PickOne(look[i].Choices, random));
            double design = Outfits.RandomDesign(_t, kind, random);
            BodyInputs inputs = With(man, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", kind), ("design", design))), ("accessories", new string[0]), ("look", BodyLook.JsWith(man.Look, drawn)));
            BodyInputs built = BuiltLike(inputs, build, random);
            return mounted ? With(built, ("mounted", true)) : With(built);
        }

        /// <summary>One list of names (ancientMan's `names` not an array of two).</summary>
        private static string[][] OneList(params string[] names) => new[] { names };

        private (string Key, string[] Choices)[] NomadLook => LookChoices(_d["NOMAD_LOOK"]);

        private CastBuild Ancient(string people, string rank) => CastBuild.Of(_d["ANCIENT_BUILD"][people][rank]);

        /// <summary>cast.js:821 xiongnuRider(random, style).</summary>
        public BodyInputs XiongnuRider(Rng random, string style = "steppeBow") =>
            AncientMan(random, Preset("steppeBow"), OneList("Yizhixie", "Hunye", "Xiutu", "Zhaoxin", "Bizhi", "Tuqi", "Huyan", "Lan", "Xubu", "Qiulin", "Gulu", "Hanxie", "Wuwei", "Juqu"), "xiongnu", style, Ancient("xiongnu", "rider"), true, NomadLook);

        /// <summary>cast.js:828 hunRider(random, style, rank).</summary>
        public BodyInputs HunRider(Rng random, string style = "steppeBow", string rank = "rider") =>
            AncientMan(random, Preset("steppeBow"), OneList("Bleda", "Ellac", "Dengizich", "Ernak", "Edeko", "Onegesius", "Berik", "Eskam", "Kursik", "Basik", "Atakam", "Uldin", "Charaton", "Oebarsius"), rank == "noble" ? "hunNoble" : "hun", style, Ancient("hun", rank), true, NomadLook);

        /// <summary>cast.js:834 lateRomanSoldier(random, style).</summary>
        public BodyInputs LateRomanSoldier(Rng random, string style = "spearOval") =>
            AncientMan(random, Preset("legionary"), new[] { new[] { "Flavius", "Aurelius", "Valerius", "Julius", "Claudius" }, new[] { "Maximus", "Severus", "Victor", "Ursus", "Dagalaifus", "Bonitus", "Sabinianus", "Gaudentius", "Iovinus", "Merobaudes" } },
                "lateRoman", style, Ancient("lateRoman", "soldier"), false, new[] { ("skinTone", new[] { "light", "lightTan", "medium" }), ("hairStyle", new[] { "buzz", "cleanShort", "midLong" }), ("facialHair", new[] { "none", "stubble", "beard" }) });

        /// <summary>cast.js:840 gothWarrior(random, style, rank, { mounted }).</summary>
        public BodyInputs GothWarrior(Rng random, string style = "spearRound", string rank = "warrior", bool mounted = false) =>
            AncientMan(random, Preset("contender"), OneList("Thorismund", "Theoderic", "Frideric", "Euric", "Athaulf", "Wallia", "Sigeric", "Fritigern", "Athanaric", "Wittigis", "Gunthamund", "Hildebrand", "Wulfila", "Sigismer"),
                rank == "noble" ? "gothNoble" : "goth", style, Ancient("goth", rank), mounted,
                new[] { ("skinTone", new[] { "light", "light", "lightTan" }), ("hairColor", new[] { "#6b4a2a", "#c9a25e", "#2a1a10", "#8a3a1c" }), ("hairStyle", new[] { "long", "midLong", "long" }), ("facialHair", new[] { "beard", "mustache", "beard", "stubble" }) });

        /// <summary>cast.js:806 REPUBLICAN_LEGIONARY: the Empire's legionary shorter by the century and a half, in Crassus's kit (CastTables').</summary>
        private BodyInputs RepublicanLegionaryBase => BodyInputs.Read(_d["REPUBLICAN_LEGIONARY"], NoLinks);

        /// <summary>cast.js:846 republicanLegionary(random, { name }): a legionary of Crassus's army, drilled.</summary>
        public BodyInputs RepublicanLegionary(Rng random, string name = null)
        {
            string roman = PickOne(new[] { "Gaius", "Lucius", "Marcus", "Publius", "Quintus", "Titus", "Gnaeus", "Sextus" }, random) + " "
                + PickOne(new[] { "Octavius", "Petronius", "Vargunteius", "Censorinus", "Ignatius", "Cassius", "Megabacchus", "Coponius", "Egnatius", "Roscius" }, random);
            return DrilledSoldier(RepublicanLegionaryBase, random, name ?? roman);
        }

        /// <summary>cast.js:857 gallicHorseman(random, style): a Gallic horseman of Publius Crassus's thousand.</summary>
        public BodyInputs GallicHorseman(Rng random, string style = "spear")
        {
            string name = PickOne(new[] { "Vercassivellaunus", "Litaviccus", "Commius", "Dumnorix", "Cingetorix", "Epasnactus", "Andecombogius", "Viridomarus", "Eporedorix", "Cotuatus" }, random);
            return With(RomanHorseman(random, style), ("name", name));
        }

        /// <summary>cast.js:863 parthianRider(random, style, rank).</summary>
        public BodyInputs ParthianRider(Rng random, string style = "steppeBow", string rank = "archer") =>
            AncientMan(random, Preset("steppeBow"), OneList("Silaces", "Arsaces", "Pacorus", "Mithridates", "Vardanes", "Gotarzes", "Phraates", "Orodes", "Vologases", "Artabanus", "Osaces", "Sinnaces", "Abdagases", "Monaeses"),
                rank == "cataphract" ? "cataphract" : "parthianArcher", style, Ancient("parthian", rank), true,
                new[] { ("skinTone", new[] { "lightTan", "medium", "tan" }), ("hairColor", new[] { "#120d0a", "#2a1a10" }), ("hairStyle", new[] { "midLong", "long" }), ("facialHair", new[] { "beard", "beard", "mustache" }) });

        // ---- cast.js:876-922: Agincourt and Cerignola ------------------------------------------------------------------------------------------

        /// <summary>cast.js:876 englishArcher(random, style): an English or Welsh archer of 1415.</summary>
        public BodyInputs EnglishArcher(Rng random, string style = "longbow")
        {
            BodyInputs b = VaryCharacter(Preset("contender"), random, "male");
            bool welsh = random.Next() < 0.3;
            string name = welsh
                ? PickOne(new[] { "Dafydd", "Hywel", "Ieuan", "Gruffydd", "Rhys", "Madog", "Owain", "Llywelyn" }, random) + " ap " + PickOne(new[] { "Llywelyn", "Gwilym", "Rhys", "Ieuan", "Hywel", "Madog" }, random)
                : PickOne(new[] { "John", "William", "Thomas", "Richard", "Robert", "Walter", "Hugh", "Roger", "Nicholas", "Simon" }, random) + " " + PickOne(new[] { "Fletcher", "Bowyer", "Archer", "Hayward", "Wode", "Lyttle", "Smyth", "Carter", "Baker", "Gamage" }, random);
            double design = Outfits.RandomDesign(_t, "archer", random);
            // (the men of 1415: not the German sallet, a helmet of about 1450 on, but the kettle hat over the same red jack, design 5, on the same throw of the dice)
            if (design == 3) design = 5;
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "light", "light", "lightTan" }, random)), ("facialHair", PickOne(new[] { "none", "stubble", "beard", "mustache" }, random)));
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", "archer"), ("design", design))), ("accessories", new string[0]), ("look", look));
            return BuiltLike(soldier, PeriodBuild("english", "archer"), random);
        }

        /// <summary>
        /// The harnesses of Agincourt's men-at-arms, knight designs of their own sets (outfitsets.json): "older", the late 14th-century one (bascinet and mail aventail, a breastplate without
        /// a back, mail between: designs 8 and 9, bare and under the jupon), and "newer", the white harness of about 1415 (design 10: the full plate, in steel not hardened through).
        /// What it rests on, and what is our judgement:
        /// - The older harness is of about 1380-1400 and was 15 to 35 years old at the battle; the bascinet with its aventail was the common head defence until then (Capwell), plate at the throat
        ///   came about 1400-1410. Waurin and Le Fevre have the French in long coats of steel to the knee, leg harness, and white harness above. No source counts either: DeVries (2015), "could only be
        ///   guessed at".
        /// - The share worn is therefore OUR JUDGEMENT, to be changed freely (scenarios.json AGINCOURT.french.harness and english.harness): of the French on foot a hump round the older harness, 3 in 5 (a fair
        ///   range is 0.40-0.75), with 1 in 5 rich enough for the newer and 1 in 5 poorer in a brigandine or a mail shirt and a kettle hat (the owner's ask of 23 December); of the picked mounted wings 1 in 3
        ///   older, the rest newer; of the English 3 in 5 older; the best goes to the first of each company, who stand in front and lead (the great lords pressed into the vanguard).
        /// - The steel (outfits.json ARMOUR_METALS): 48 pieces of the 14th century (Williams 2003): 29 % iron, 35 % low-carbon steel, 23 % medium-carbon not hardened through, 12 % hardened: "lowSteel" 1.2
        ///   (range 1.0-1.8). North Italian marked armour of the 15th century (Williams, 72 pieces): 33 low-carbon and 35 medium-carbon, 28 not hardened, 29 partly, 19 well; unmarked, 12 of 44 hardened at
        ///   all: between the two, "steel" 1.35 (range 1.2-1.6), not the 1.8 of the best harness of about 1480.
        /// (A poorer harness is not a poorer fighter: he keeps the knight's skill and heart, not the hired footman's, whose kit it is: outfits.json knight.skill, knight.courage.)
        /// </summary>
        private BodyInputs InHarness(BodyInputs man, string harness, bool jupon = false) =>
            harness == null ? man
            : harness == "brigandine" || harness == "mail" ? With(man, ("skill", _t.Outfits.Outfits["knight"].Skill), ("outfit", Outfit(("kind", "footman"), ("design", harness == "mail" ? 2.0 : 0.0), ("courage", _t.Outfits.Outfits["knight"].Courage))))
            : With(man, ("outfit", BodyOutfit.JsWith(man.Outfit, ("design", harness == "older" ? jupon ? 9.0 : 8.0 : harness == "covered" ? 11.0 : 10.0))));

        /// <summary>cast.js:887 englishManAtArms(random, style); in one of the harnesses of 1415 (<see cref="InHarness"/>) where one is named.</summary>
        public BodyInputs EnglishManAtArms(Rng random, string style = "longsword", string harness = null, bool jupon = false) =>
            InHarness(BuiltLike(NobleKnight(random, style), PeriodBuild("english", "manAtArms"), random), harness, jupon);

        /// <summary>cast.js:896 frenchKnight(random, style, { mounted }); in one of the harnesses of 1415 (<see cref="InHarness"/>) where one is named.</summary>
        public BodyInputs FrenchKnight(Rng random, string style = "longsword", bool mounted = false, string harness = null, bool jupon = false)
        {
            BodyInputs knight = NobleKnight(random, style);
            string name = PickOne(new[] { "Messire", "Messire", "Sire" }, random) + " "
                + PickOne(new[] { "Jean", "Guillaume", "Charles", "Louis", "Pierre", "Jacques", "Robert", "Antoine", "Philippe", "Raoul" }, random) + " "
                + PickOne(new[] { "de Croÿ", "d'Albret", "de Rambures", "de Bournonville", "de Montmorency", "de Bacqueville", "de Hangest", "d'Aumont", "de Lannoy", "de Saveuse" }, random);
            BodyInputs built = BuiltLike(With(knight, ("name", name)), PeriodBuild("french", "knight"), random);
            built = InHarness(built, harness, jupon);
            // (of 1503 and later: not the plain harness and snouted bascinet of about 1415, design 1, but the one of 1480)
            if (harness == null && built.Outfit.Design == 1) built = With(built, ("outfit", BodyOutfit.JsWith(built.Outfit, ("design", 0.0))));
            return mounted ? With(built, ("mounted", true)) : built;
        }

        /// <summary>cast.js:908 pikeman(random, people, style): a Swiss or a Landsknecht pikeman of 1503.</summary>
        public BodyInputs Pikeman(Rng random, string people = "swiss", string style = "pike")
        {
            BodyInputs b = VaryCharacter(Preset("contender"), random, "male");
            string name = people == "swiss"
                ? PickOne(new[] { "Hans", "Ueli", "Heini", "Rudolf", "Jörg", "Kaspar", "Peter", "Werner" }, random) + " " + PickOne(new[] { "von Uri", "Zurbriggen", "Ammann", "Kälin", "Stauffacher", "Imhof", "Schwarzmurer", "Winkelried" }, random)
                : PickOne(new[] { "Hans", "Jakob", "Lienhard", "Wolf", "Michel", "Konrad", "Sebastian", "Ulrich" }, random) + " " + PickOne(new[] { "Schertlin", "Frundsberg", "Weber", "Kessler", "Gruber", "Bauer", "Vogt", "Raidt" }, random);
            double design = Outfits.RandomDesign(_t, "footman", random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "light", "lightTan" }, random)), ("facialHair", PickOne(new[] { "beard", "mustache", "stubble", "beard" }, random)));
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", "footman"), ("design", design))), ("accessories", new string[0]), ("look", look));
            return BuiltLike(soldier, PeriodBuild(people, "pike"), random);
        }

        /// <summary>cast.js:918 frenchFoot(random, style): a Gascon crossbowman of 1503.</summary>
        public BodyInputs FrenchFoot(Rng random, string style = "crossbow", string year = null)
        {
            BodyInputs b = FootSoldier(random, style);
            // (a third of the Gascons of 1503 in the quilted jack with puffed sleeves, footman design 9, and not in iron: the coordinator's word, 12-25, after reference photographs 57 to 60;
            // the retinues of Agincourt, who come from here too, are ninety years too early for it)
            if (year == "1503" && random.Next() < 1 / 3.0) b = With(b, ("outfit", Outfit(("kind", "footman"), ("design", 9.0))));
            // (and in 1415, on the same throw of the dice, not the pieces of two generations later: the brigandine with the Burgundian hat gives way to a jack with a mail cape, design 10; the one with the German sallet to the kettle hat, 0; the breastplate and sallet to a mail shirt, 2)
            if (year == "1415" && b.Outfit.Design is 1 or 3 or 4) b = With(b, ("outfit", Outfit(("kind", "footman"), ("design", b.Outfit.Design == 4 ? 10.0 : b.Outfit.Design == 3 ? 2.0 : 0.0))));
            string name = PickOne(new[] { "Arnaud", "Bernard", "Guilhem", "Peyre", "Ramon", "Bertrand", "Sans", "Joan" }, random) + " "
                + PickOne(new[] { "de Lescun", "Barrère", "Lafitte", "Cazaux", "Labat", "Pujol", "Darrigrand", "Lacoste" }, random);
            return BuiltLike(With(b, ("name", name)), PeriodBuild("french", "foot"), random);
        }

        // ---- cast.js:933-971: the Opium War --------------------------------------------------------------------------------------------------

        /// <summary>cast.js:933 qingMan(random, style, rank): a Green Standard soldier, a villager of Sanyuanli, or a Guangxi brave.</summary>
        public BodyInputs QingMan(Rng random, string style = "matchlock", string rank = "greenStandard")
        {
            BodyInputs b = VaryCharacter(rank == "brave" ? Preset("guangxiBrave") : Preset("greenStandard"), random, "male");
            string kind = rank == "villager" ? "cantonVillager" : "greenStandard";
            double design = rank == "villager" ? Outfits.RandomDesign(_t, kind, random) : rank == "brave" ? 4 : Math.Floor(random.Next() * 4);
            string name = PickOne(Names("QING_NAMES", 0), random) + " " + PickOne(Names("QING_NAMES", 1), random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "lightTan", "lightTan", "tan", "medium" }, random)), ("hairColor", "#120d0a"), ("hairStyle", "buzz"), ("faceRegion", "chinese"));
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", kind), ("design", design))), ("accessories", new string[0]), ("look", look));
            if (rank == "villager") soldier.JsDelete("skill");
            return BuiltLike(soldier, PeriodBuild("qing1841", rank), random);
        }

        /// <summary>cast.js:951 britishSoldier(random, style, rank): a man of the British line or a sepoy of the Madras Native Infantry.</summary>
        public BodyInputs BritishSoldier(Rng random, string style = "flintlock", string rank = "line")
        {
            BodyInputs b = VaryCharacter(Preset("lineInfantry"), random, "male");
            bool sepoy = rank == "sepoy";
            string table = sepoy ? "SEPOY_NAMES" : "BRITISH_NAMES";
            string name = PickOne(Names(table, 0), random) + " " + PickOne(Names(table, 1), random);
            BodyLook look = sepoy
                ? BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "tan", "tan", "deep", "medium" }, random)), ("hairColor", "#120d0a"), ("eyeColor", "brown"), ("faceRegion", "southIndia"), ("facialHair", PickOne(new[] { "mustache", "mustache", "none" }, random)))
                : BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "light", "light", "lightTan" }, random)), ("facialHair", PickOne(new[] { "none", "none", "stubble", "mustache" }, random)));
            double design = sepoy ? 5 : Math.Floor(random.Next() * 2);
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", "lineInfantry"), ("design", design))), ("accessories", new string[0]), ("look", look));
            return BuiltLike(soldier, sepoy ? PeriodBuild("madras", "sepoy") : PeriodBuild("british1841", rank), random);
        }

        /// <summary>cast.js:968 qingGeneral(random, style): the Qing side's general, a banner officer who leads and goes in at the head.</summary>
        public BodyInputs QingGeneral(Rng random, string style = "dao")
        {
            BodyInputs officer = Bannerman(random, style, "banner", 0);
            string name = PickOne(new[] { "Asitan", "Duolong", "Fulehe", "Haiying", "Kesingge", "Nayanbao" }, random);
            return With(officer, ("name", name), ("leads", true), ("charging", 2.5));
        }

        // ---- cast.js:980-1014: Pavia and Otumba ---------------------------------------------------------------------------------------------

        /// <summary>cast.js:980 landsknecht(random, style): a pikeman, or a Doppelsöldner with the two-hand sword.</summary>
        public BodyInputs Landsknecht(Rng random, string style = "pike")
        {
            if (style != "zweihander") return Pikeman(random, "landsknecht", style);
            BodyInputs b = VaryCharacter(Preset("doppelsoeldner"), random, "male");
            string name = PickOne(new[] { "Hans", "Jakob", "Lienhard", "Wolf", "Michel", "Konrad", "Sebastian", "Ulrich", "Jörg", "Kaspar" }, random) + " "
                + PickOne(new[] { "Schertlin", "Weber", "Kessler", "Gruber", "Bauer", "Vogt", "Raidt", "Fuchs", "Hirschauer" }, random);
            string skinTone = PickOne(new[] { "light", "lightTan" }, random);
            string hairColor = PickOne(new[] { "#5a3220", "#2a1a10", "#6b4a2a", "#c9a25e" }, random);
            string facialHair = PickOne(new[] { "beard", "beard", "mustache" }, random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", skinTone), ("hairColor", hairColor), ("facialHair", facialHair));
            double design = Outfits.RandomDesign(_t, "landsknecht", random);
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", "landsknecht"), ("design", design))), ("accessories", new string[0]), ("look", look));
            return BuiltLike(soldier, PeriodBuild("landsknecht", "pike"), random);
        }

        /// <summary>cast.js:995 frenchPike(random, style, rank): a Swiss pikeman or a Landsknecht of the Black Band.</summary>
        public BodyInputs FrenchPike(Rng random, string style = "pike", string rank = "swiss")
        {
            bool black = rank == "blackBand";
            BodyInputs man = Pikeman(random, black ? "landsknecht" : "swiss", style);
            double design = black ? Num("BLACK_BAND_DESIGN") : PickOne(Numbers(_d["SWISS_DESIGNS"]), random);
            return With(man, ("outfit", BodyOutfit.JsWith(man.Outfit, ("design", design))));
        }

        /// <summary>cast.js:1010 otumbaWarrior(random, style, rank): a Mexica warrior, one of the orders, or a Tlaxcalan ally.</summary>
        public BodyInputs OtumbaWarrior(Rng random, string style = "macuahuitl", string rank = "warrior")
        {
            if (rank == "tlaxcalan") return MexicaWarrior(random, style, "warrior", "Tlaxcala", Num("TLAXCALA_BAND"));
            if (rank == "elite") return MexicaWarrior(random, style, "elite");
            return MexicaWarrior(random, style, "warrior", null, PickOne(Numbers(_d["MEXICA_BANDS"]), random));
        }

        // ---- cast.js:1025-1088: Hattin, the Thirty, Malta ---------------------------------------------------------------------------------------

        /// <summary>The foot of Hattin and Mohi: mail, coif and nasal helmet in one of three surcoats (footman designs 6 to 8), not the brigandines of two and three hundred years later.</summary>
        private static double FootOf1200(Rng random) => 6 + Math.Floor(random.Next() * 3);

        /// <summary>cast.js:1025 crusader(random, style, rank, { mounted }): a brother of the Temple, a sergeant brother, or a man of the foot.</summary>
        public BodyInputs Crusader(Rng random, string style = "templar", string rank = "brother", bool mounted = false)
        {
            bool order = rank != "foot";
            BodyInputs b = VaryCharacter(order ? Preset("templar") : Preset("contender"), random, "male");
            string name = (order ? "Brother " : "") + PickOne(Names("FRANK_NAMES", 0), random) + " " + PickOne(Names("FRANK_NAMES", 1), random);
            BodyOutfit outfit = order ? Outfit(("kind", "templar"), ("design", rank == "sergeant" ? 1.0 : 0.0)) : Outfit(("kind", "footman"), ("design", FootOf1200(random)));
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "light", "lightTan", "lightTan", "tan" }, random)), ("facialHair", PickOne(new[] { "beard", "beard", "mustache", "stubble" }, random)));
            BodyInputs built = BuiltLike(With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", outfit), ("accessories", new string[0]), ("look", look)), PeriodBuild("hospitaller", rank == "brother" ? "knight" : "sergeant"), random);
            return mounted ? With(built, ("mounted", true)) : built;
        }

        /// <summary>cast.js:1042 ayyubidRider(random, style, rank): a Turkman horse archer or one of the sultan's mamluks; every one rode.</summary>
        public BodyInputs AyyubidRider(Rng random, string style = "steppeBow", string rank = "light")
        {
            bool heavy = rank == "askari";
            string kind = heavy ? "ottomanHeavy" : "steppeLight";
            BodyInputs b = VaryCharacter(heavy ? Preset("sipahi") : Preset("steppeBow"), random, "male");
            string name = PickOne(Names("AYYUBID_NAMES", 0), random) + " " + PickOne(Names("AYYUBID_NAMES", 1), random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "lightTan", "tan", "medium" }, random)), ("hairColor", "#120d0a"), ("facialHair", PickOne(new[] { "beard", "beard", "mustache" }, random)));
            double design = Outfits.RandomDesign(_t, kind, random);
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", kind), ("design", design))), ("accessories", new string[0]), ("look", look));
            return With(BuiltLike(soldier, PeriodBuild("steppe", heavy ? "heavy" : "light"), random), ("mounted", true));
        }

        /// <summary>cast.js:1053 saladinAtHattin(): the sultan himself (body.js PRESETS.saladin), mounted, at the head of his army.</summary>
        public BodyInputs SaladinAtHattin()
        {
            BodyInputs sultan = BodyInputsClone.Of(Preset("saladin"));
            sultan.JsDelete("hero");
            return BodyInputs.JsWith(sultan, ("leads", true), ("mounted", true));
        }

        /// <summary>cast.js:1071 thirtyMan(random, style, side): a man-at-arms of the Combat of the Thirty.</summary>
        public BodyInputs ThirtyMan(Rng random, string style = "longsword", string side = "breton")
        {
            BodyInputs knight = NobleKnight(random, style, "1351");
            string name = PickOne(Strings(_d["THIRTY_NAMES"][side]), random);
            return BuiltLike(With(knight, ("name", name)), side == "breton" ? PeriodBuild("french", "knight") : PeriodBuild("english", "manAtArms"), random);
        }

        /// <summary>cast.js:1081 malteseMan(random, style): a man of the Maltese militia of 1565.</summary>
        public BodyInputs MalteseMan(Rng random, string style = "spear")
        {
            BodyInputs b = VaryCharacter(Preset("contender"), random, "male");
            string name = PickOne(new[] { "Ġużeppi", "Mikiel", "Pawlu", "Toni", "Ġwann", "Luqa", "Franġisku", "Ċensu", "Andrija", "Nikola" }, random) + " "
                + PickOne(new[] { "Borg", "Camilleri", "Vella", "Farrugia", "Zammit", "Galea", "Grech", "Mifsud", "Caruana", "Bonnici" }, random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "lightTan", "tan", "tan" }, random)), ("hairColor", "#1a120c"), ("eyeColor", "brown"), ("facialHair", PickOne(new[] { "beard", "mustache", "stubble" }, random)));
            double design = PickOne(Numbers(_d["MALTESE_DESIGNS"]), random);
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", "footman"), ("design", design))), ("accessories", new string[0]), ("look", look));
            return BuiltLike(soldier, PeriodBuild("french", "foot"), random);
        }

        // ---- cast.js:1139 orderMan ------------------------------------------------------------------------------------------------------------

        /// <summary>cast.js:1139 orderMan(random, rank, style): a man of the Order of the Plumb Line (a woman ORDER_WOMEN's share of the time).</summary>
        public BodyInputs OrderMan(Rng random, string rank = "beta", string style = "warhammer")
        {
            DataNode spec = _d["ORDER_RANKS"][rank];
            DataNode women = _d["ORDER_WOMEN"];
            DataNode weights = women["ranks"];
            double weight = weights.Has(rank) ? weights[rank].Number() : 1;
            string sex = random.Next() < women["share"].Number() * weight ? "female" : "male";
            BodyInputs b = VaryCharacter(Preset(spec["base"].Text()), random, sex);
            DataNode names = sex == "female" ? _d["ORDER_SISTERS"] : _d["ORDER_NAMES"];
            string name = PickOne(Strings(names[0]), random) + " " + PickOne(Strings(names[1]), random);
            var outfitKeys = new List<(string, object)> { ("kind", spec["kind"].Text()), ("design", spec["design"].Number()) };
            if (spec.Has("under")) outfitKeys.Add(("under", spec["under"].Text()));
            if (spec.Has("horse")) outfitKeys.Add(("horse", spec["horse"].Text()));
            string beard = PickOne(new[] { "none", "stubble", "beard" }, random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "light", "lightTan", "tan" }, random)), ("facialHair", sex == "female" ? "none" : beard));
            var keys = new List<(string, object)>
            {
                ("sex", sex), ("name", name), ("style", style), ("outfit", Outfit(outfitKeys.ToArray())), ("accessories", new string[0]), ("look", look),
                ("pod", _d["ORDER_PODS"][rank].Text()), ("makes", new TableMap<string>(new[] { "matchlock" }, new[] { "plumbLine" }, null)),
            };
            if (spec.Has("arms")) keys.Add(("arms", BodyInputsArms.Read(spec["arms"], NoLinks)));
            if (spec.Has("pistol")) keys.Add(("pistol", JsValue.Of(spec["pistol"].Text())));
            BodyInputs soldier = With(b, keys.ToArray());
            DataNode buildNode = spec["build"];
            double heightCm = sex == "female" ? buildNode["heightCm"].Number() - _d["CAST"]["sexHeight"].Number() + women["taller"].Number() : buildNode["heightCm"].Number();
            CastBuild build = CastBuild.Of(buildNode);
            if (sex == "female")
            {
                double baseHeight = build.HeightCm;
                build = build.Copy();
                build.HeightCm = heightCm;
                build.WeightKg = build.WeightKg * _d["CAST"]["sexBuild"].Number() * JsMath.Pow(heightCm / baseHeight, 2);
            }
            BodyInputs built = BuiltLike(soldier, build, random);
            return spec.Has("mounted") && spec["mounted"].Bool() ? With(built, ("mounted", true)) : built;
        }
    }
}
