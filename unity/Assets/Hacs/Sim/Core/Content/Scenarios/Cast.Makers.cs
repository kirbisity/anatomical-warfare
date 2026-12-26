// src/cast.js (slice B6a), line for line: the makers the scenario levels call (scenarios.js:12-19's imports), each in the source's order of
// draws (an object literal's values in their order, left to right). The machinery is Cast.Core.cs. Not ported (no scenario level calls them;
// B6b's custom battles and the sandbox do): randomCharacter, randomBoxer, randomGladiator, variedMan, weightOf, starvedRebel, knight, soheiMonk.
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
        private readonly TableLinks NoLinks = new TableLinks();

        /// <summary>An outfit literal `{ k: v, ... }`.</summary>
        private static BodyOutfit Outfit(params (string Key, object Value)[] entries) => BodyOutfit.JsLiteral(entries);

        /// <summary>A side's `tint` (scenarios.js SEKIGAHARA_EAST.tint, a table's object), as the outfit holds it; null for null.</summary>
        public BodyOutfitTint TintOf(DataNode tint) => tint == null || tint.IsNull ? null : BodyOutfitTint.Read(tint, NoLinks);

        /// <summary>A man's `arms: { second }` as scenarios.js:1119 writes it (the lead maul at the belt).</summary>
        public BodyInputsArms ArmsOf(string second) => BodyInputsArms.Read(Hacs.Sim.Foundation.Data.ParseJson("{\"second\":\"" + second + "\"}", "scenarios.js arms"), NoLinks);

        private bool Ranged(string style) => style != null && _t.Moves.Styles.TryGetValue(style, out StyleSpec spec) && spec.Ranged != null;

        private string[] Names(string table, int index) => Strings(_d[table][index]);

        private double Num(string name) => _d[name].Number();

        // ---- cast.js:246-345 ----------------------------------------------------------------------------------------------------------------

        /// <summary>cast.js:246 rebel(random): a rebel peasant, a commoner with a pitchfork, thin or stout.</summary>
        public BodyInputs Rebel(Rng random)
        {
            BodyInputs b = VaryCharacter(Preset("spear"), random);
            double bmi = 18.5 + random.Next() * 6.5;
            string name = b.Name + " the " + PickOne(new[] { "Miller", "Smith", "Thatcher", "Carter", "Cooper", "Tanner", "Fletcher", "Reeve" }, random);
            double age = Js.Round(16 + random.Next() * 40);
            double heightCm = Js.Round(b.HeightCm + Jitter(random) * 6);
            double exercise = 0.25 + random.Next() * 0.4;
            string[] accessories = random.Next() < 0.6 ? new[] { "headWrap" } : new string[0];
            return AtBuild(With(b, ("name", name), ("age", age), ("heightCm", heightCm), ("exercise", exercise), ("accessories", accessories), ("simple", true)), bmi);
        }

        /// <summary>cast.js:320 swatOfficer(random, style): armed with a pistol or a baton, in the full kit.</summary>
        public BodyInputs SwatOfficer(Rng random, string style = "handgun")
        {
            BodyInputs b = VaryCharacter(style == "handgun" ? Preset("handgun") : Preset("baton"), random);
            string name = PickOne(new[] { "Officer", "Sgt.", "Cpl." }, random) + " " + PickOne(new[] { "Reyes", "Cole", "Novak", "Burke", "Ortiz", "Hale", "Kowalski", "Price", "Walsh", "Okafor" }, random);
            return Normalise(With(b, ("name", name), ("style", style), ("outfit", Outfit(("kind", "swat"), ("design", 0.0)))));
        }

        /// <summary>cast.js:329 infantrySoldier(random): a modern infantry rifleman.</summary>
        public BodyInputs InfantrySoldier(Rng random)
        {
            BodyInputs b = VaryCharacter(Preset("infantry"), random);
            string name = PickOne(new[] { "Pvt.", "PFC", "Spc.", "Cpl.", "Sgt." }, random) + " " + PickOne(new[] { "Herrera", "Miller", "Johnson", "Nguyen", "Davis", "Garcia", "Wright", "Kim", "Thompson", "Jackson", "Lopez", "Carter" }, random);
            return Normalise(With(b, ("name", name), ("style", "rifle"), ("outfit", Outfit(("kind", "infantry"), ("design", Outfits.RandomDesign(_t, "infantry", random))))));
        }

        /// <summary>cast.js:336 yakuza(random, style): bare-backed and tattooed, with a knife, a katana or a pistol.</summary>
        public BodyInputs Yakuza(Rng random, string style = "knife")
        {
            BodyInputs b = VaryCharacter(Preset("knife"), random, "male");
            string name = PickOne(new[] { "Kenji", "Takeshi", "Daisuke", "Ryota", "Shin", "Hiroshi", "Kazuo", "Tetsu", "Goro", "Masa" }, random) + " " + PickOne(new[] { "Mori", "Kuroda", "Ishida", "Sato", "Ono", "Fujita", "Endo", "Kanda" }, random);
            string[] accessories = random.Next() < 0.4 ? new[] { "hat" } : new string[0];
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "lightTan", "medium", "light" }, random)), ("hairColor", "#120d0a"));
            return Normalise(With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", "yakuza"), ("design", 0.0))), ("accessories", accessories), ("look", look)));
        }

        // ---- cast.js:352-454: Japan, the Ming, the banners, Europe's and the Americas' soldiers --------------------------------------------

        /// <summary>The default rank of sengokuWarrior (cast.js:352): an ashigaru for a spear, a bow or the yumi, else a samurai.</summary>
        public static string SengokuRank(string style) => style == "spear" || style == "bow" || style == "archerYumi" ? "ashigaru" : "samurai";

        /// <summary>
        /// cast.js:352 sengokuWarrior(random, side, style, rank): a samurai or an ashigaru of one side, in its colours (`side`: `{ tint, banner }`,
        /// a table's object; null: wokouSamurai's `{ tint: null, banner: null }`).
        /// </summary>
        public BodyInputs SengokuWarrior(Rng random, DataNode side, string style, string rank = null)
        {
            rank ??= SengokuRank(style);
            bool ashigaru = rank == "ashigaru";
            if (style == "spear") style = "yari";
            BodyInputs b = VaryCharacter(ashigaru ? Preset("spear") : Preset("samurai"), random, "male");
            // (every fight that calls this is of 1550 to 1600: no ō-yoroi, the source's other pick, which was three centuries old by then; the draw is still made)
            string kind = ashigaru ? "ashigaru" : PickOne(new[] { "samuraiTosei", "samuraiTosei" }, random);
            string name = PickOne(new[] { "Ii", "Honda", "Shimazu", "Kobayakawa", "Ōtani", "Ukita", "Kuroda", "Hosokawa", "Katō", "Fukushima", "Konishi", "Sanada" }, random) + " "
                + PickOne(new[] { "Naomasa", "Tadakatsu", "Yoshihiro", "Hideaki", "Yoshitsugu", "Hideie", "Nagamasa", "Tadaoki", "Kiyomasa", "Masanori", "Yukimura", "Takatora" }, random);
            double design = Outfits.RandomDesign(_t, kind, random);
            BodyOutfitTint tint = side == null ? null : TintOf(side["tint"]);
            // cast.js:361 `banner: side.banner`: a side with no banner key gives the outfit a banner key holding undefined, one with `banner: null`
            // null (plain and JSON.stringify tell them apart, physics.js:2734's `??` does not): kept apart, as the source keeps them.
            object banner = side == null || (side.Has("banner") && side["banner"].IsNull) ? null : !side.Has("banner") ? JsValue.Undefined : (object)side["banner"].Text();
            BodyOutfit outfit = Outfit(("kind", kind), ("design", design), ("tint", tint), ("banner", banner));
            BodyInputs man = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", outfit), ("accessories", kind == "ashigaru" ? new string[0] : new[] { "crest" }));
            return BuiltLike(man, PeriodBuild("japanese", ashigaru ? "ashigaru" : "samurai"), random);
        }

        /// <summary>cast.js:371 mingSoldier(random, style, rank, { people, design }): a Ming soldier, built like his side's other men.</summary>
        public BodyInputs MingSoldier(Rng random, string style = "spear", string rank = "garrison", string people = "ming", double? design = null)
        {
            BodyInputs preset = rank == "elite" || rank == "ironMan" ? Preset("guandao") : rank == "brigandine" || rank == "eliteInfantry" ? Preset("swordShield") : Preset("mingSpear");
            BodyInputs b = VaryCharacter(preset, random, "male");
            string kind = rank switch { "garrison" => "mingGarrison", "brigandine" => "mingBrigandine", "eliteInfantry" => "mingEliteInfantry", "elite" => "mingElite", "ironMan" => "ironMan", _ => null };
            string name = PickOne(new[] { "Wang", "Li", "Zhang", "Liu", "Chen", "Yang", "Zhao", "Huang", "Zhou", "Wu", "Qi", "Luo" }, random) + " "
                + PickOne(new[] { "Da", "Er", "San", "Si", "Wu", "Liu", "Hu", "Bao", "Shun", "Gui", "Fu", "Ming" }, random);
            double drawn = design ?? Outfits.RandomDesign(_t, kind, random);
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", kind), ("design", drawn))), ("accessories", new string[0]));
            return BuiltLike(soldier, PeriodBuild(people, rank), random);
        }

        /// <summary>cast.js:383 bannerman(random, style, rank, { design, mounted }): a man of the Eight Banners, or a Bayara of the guard.</summary>
        public BodyInputs Bannerman(Rng random, string style = "spear", string rank = "banner", double? design = null, bool mounted = false)
        {
            string kind = rank == "bayara" ? "bayara" : "bannerArmour";
            BodyInputs b = VaryCharacter(rank == "bayara" ? Preset("bayara") : Preset("bannerBow"), random, "male");
            string name = PickOne(new[] { "Akdun", "Baturu", "Mergen", "Hūsun", "Erdemu", "Fulu", "Sure", "Kicebe", "Ilan", "Duin", "Tulai", "Gaha" }, random);
            bool front = rank == "banner" && !Ranged(style);
            double drawn = design ?? Outfits.RandomDesign(_t, kind, random);
            BodyOutfit outfit = front ? Outfit(("kind", kind), ("design", drawn), ("under", "mail")) : Outfit(("kind", kind), ("design", drawn));
            BodyInputs soldier = mounted
                ? With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", outfit), ("accessories", new string[0]), ("mounted", true))
                : With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", outfit), ("accessories", new string[0]));
            return BuiltLike(soldier, PeriodBuild("jurchen", rank), random);
        }

        /// <summary>cast.js:400 europeanSoldier(random, type): a conquistador of the 1510s-20s, or a VOC soldier of the 1660s.</summary>
        public BodyInputs EuropeanSoldier(Rng random, string type = "rodelero")
        {
            (string kind, string style, double[] designs, string people) = type switch
            {
                "hidalgo" => ("conquistadorPlate", "espada", new[] { 0.0, 1, 2, 4 }, "spanish"),
                "rodelero" => ("conquistadorQuilted", "espadaRodela", new[] { 0.0, 1, 2, 4 }, "spanish"),
                "arquebusier" => ("conquistadorQuilted", "matchlock", new[] { 0.0, 1, 2, 4 }, "spanish"),
                "pikeman" => ("conquistadorPlate", "pike", new[] { 3.0 }, "dutch"),
                "halberdier" => ("conquistadorPlate", "halberd", new[] { 3.0 }, "dutch"),
                "musketeer" => ("conquistadorQuilted", "matchlock", new[] { 3.0 }, "dutch"),
                "officer" => ("conquistadorPlate", "espada", new[] { 3.0 }, "dutch"),
                _ => throw new ArgumentException("europeanSoldier: no kit " + type + " (the source reads undefined)"),
            };
            string[][] names = people == "dutch"
                ? new[] { new[] { "Jan", "Pieter", "Hendrik", "Willem", "Cornelis", "Thomas", "Jacob", "Dirk" }, new[] { "Pedel", "Coyett", "de Vries", "Jansen", "van Dam", "Bakker", "Visser", "de Graaf" } }
                : new[] { new[] { "Pedro", "Gonzalo", "Juan", "Diego", "Alonso", "Andrés", "Francisco", "Hernán", "Rodrigo", "Martín" }, new[] { "de Alvarado", "de Sandoval", "de Olid", "Díaz", "de Ordaz", "de Ávila", "de Tapia", "Velázquez", "de Lugo", "Núñez" } };
            BodyInputs b = VaryCharacter(Preset("contender"), random, "male");
            string name = PickOne(names[0], random) + " " + PickOne(names[1], random);
            double design = PickOne(designs, random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "light", "lightTan" }, random)), ("facialHair", PickOne(new[] { "beard", "mustache", "stubble" }, random)));
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", kind), ("design", design))), ("accessories", new string[0]), ("look", look));
            return BuiltLike(soldier, PeriodBuild(people, type == "hidalgo" || type == "officer" ? "officer" : "soldier"), random);
        }

        /// <summary>cast.js:421 mexicaWarrior(random, style, rank, { people, band }).</summary>
        public BodyInputs MexicaWarrior(Rng random, string style = "macuahuitl", string rank = "warrior", string people = null, double? band = null)
        {
            string kind = rank == "elite" ? "mexicaElite" : "mexicaWarrior";
            BodyInputs b = VaryCharacter(Preset("contender"), random, "male");
            string city = JsObj.Truthy(people) ? "of " + people : PickOne(new[] { "of Tlatelolco", "of Tenochtitlan", "of Texcoco", "of Tlacopan", "of Coyoacan" }, random);
            string name = PickOne(new[] { "Cuauhtli", "Ocelotl", "Mazatl", "Tochtli", "Yaotl", "Tecuani", "Huitzil", "Matlal", "Coaxoch", "Tenoch" }, random) + " " + city;
            double design = band ?? Outfits.RandomDesign(_t, kind, random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "tan", "medium" }, random)), ("hairStyle", "midLong"), ("hairColor", "#120d0a"), ("facialHair", "none"));
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", kind), ("design", design))), ("accessories", new string[0]), ("look", look));
            return BuiltLike(soldier, PeriodBuild("mexica", rank), random);
        }

        /// <summary>cast.js:436 roninWarrior(random, style): a masterless samurai, a third of the swordsmen with both swords.</summary>
        public BodyInputs RoninWarrior(Rng random, string style = "ronin")
        {
            BodyInputs b = VaryCharacter(Preset("samurai"), random, "male");
            string name = PickOne(new[] { "Miyamoto", "Sasaki", "Ito", "Okada", "Mori", "Kato", "Abe", "Ueda" }, random) + " " + PickOne(new[] { "Jubei", "Kojiro", "Gonbei", "Sakon", "Hanzo", "Tadashi", "Isamu", "Genji" }, random);
            double design = Outfits.RandomDesign(_t, "ronin", random);
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", "ronin"), ("design", design))), ("accessories", new[] { "kasa" }), ("charging", Num("RONIN_CHARGING")));
            BodyInputs built = BuiltLike(soldier, PeriodBuild("japanese", "ronin"), random);
            return style == "ronin" && random.Next() < Num("RONIN_TWO_SWORDS") ? With(built, ("style", "nito")) : built;
        }

        /// <summary>cast.js:477 edoSamurai(random, style, rank): an Akō rōnin of 1703, one of Kira's household, or one of Saigō's men of 1877.</summary>
        public BodyInputs EdoSamurai(Rng random, string style = "katana", string rank = "ako")
        {
            BodyInputs b = VaryCharacter(Preset("samurai"), random, "male");
            DataNode names = _d["EDO_NAMES"][rank];
            string name = PickOne(Strings(names[0]), random) + " " + PickOne(Strings(names[1]), random);
            // (Drawn whatever the rank, so each rank's men are made from the same draws.)
            double design = Outfits.RandomDesign(_t, "ronin", random);
            BodyOutfit outfit = rank == "ako"
                ? Outfit(("kind", "ronin"), ("design", Num("AKO_RAID_DESIGN")), ("courage", 1.0), ("frenzy", true))
                : rank == "retainer" ? Outfit(("kind", "ronin"), ("design", design), ("courage", Num("RETAINER_ROUSED"))) : Outfit(("kind", "ronin"), ("design", design));
            BodyInputs soldier = rank == "retainer"
                ? With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", outfit), ("accessories", new string[0]))
                : With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", outfit), ("accessories", new string[0]), ("charging", Num("RONIN_CHARGING")));
            return BuiltLike(soldier, PeriodBuild("japanese", rank), random);
        }

        /// <summary>cast.js:496 imperialSoldier(random, style): a conscript of the Imperial Japanese Army, 1877.</summary>
        public BodyInputs ImperialSoldier(Rng random, string style = "flintlock")
        {
            BodyInputs b = VaryCharacter(Preset("lineInfantry"), random, "male");
            DataNode names = _d["EDO_NAMES"]["conscript"];
            string name = PickOne(Strings(names[0]), random) + " " + PickOne(Strings(names[1]), random);
            string skinTone = PickOne(new[] { "lightTan", "lightTan", "tan" }, random);
            string facialHair = PickOne(new[] { "none", "none", "mustache" }, random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", skinTone), ("hairColor", "#120d0a"), ("eyeColor", "brown"), ("hairStyle", "buzz"), ("facialHair", facialHair), ("faceRegion", "japanese"));
            double design = Outfits.RandomDesign(_t, "imperialArmy", random);
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", "imperialArmy"), ("design", design))), ("accessories", new string[0]), ("look", look));
            return BuiltLike(soldier, PeriodBuild("japanese", "conscript"), random);
        }

        /// <summary>cast.js:530 wokouSamurai(random, style, side): a samurai gone raiding, who comes on at a run (`side` null: no colours).</summary>
        public BodyInputs WokouSamurai(Rng random, string style = "katana", DataNode side = null) =>
            With(SengokuWarrior(random, side, style, "samurai"), ("charging", Num("RAIDER_CHARGING")));

        /// <summary>cast.js:539 wokouRaider(random, style, people): a sea raider of the 1550s. (No ō-yoroi among them, WOKOU_KIT samurai 0: it was two centuries old by then; that share is in a dō-maru.)</summary>
        public BodyInputs WokouRaider(Rng random, string style = "dao", string people = "chinese")
        {
            bool japanese = people == "japanese";
            BodyInputs b = VaryCharacter(japanese ? Preset("samurai") : Preset("mingDao"), random, "male");
            string name = japanese
                ? PickOne(new[] { "Miyamoto", "Sasaki", "Ito", "Okada", "Mori", "Kato", "Abe", "Ueda" }, random) + " " + PickOne(new[] { "Jubei", "Kojiro", "Gonbei", "Sakon", "Hanzo", "Tadashi", "Isamu", "Genji" }, random)
                : PickOne(new[] { "Xu", "Wang", "Lin", "Chen", "Huang", "Ye", "Mao", "Hong" }, random) + " " + PickOne(new[] { "Hai", "Zhi", "Dong", "Ma", "San", "Bao", "Lang", "Shan" }, random);
            double roll = random.Next();
            DataNode kit = _d["WOKOU_KIT"][people];
            double none = kit["none"].Number(), piece = kit["piece"].Number(), samurai = kit["samurai"].Number();
            string kind = roll < none ? "wokou" : roll < none + piece ? "wokouArmoured" : roll < 1 - samurai ? "ashigaru" : "samurai";
            double design = Outfits.RandomDesign(_t, kind, random);
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", kind), ("design", design))), ("accessories", new string[0]), ("charging", Num("RAIDER_CHARGING")));
            return BuiltLike(soldier, japanese ? PeriodBuild("japanese", "raider") : PeriodBuild("mingSouth", "raider"), random);
        }

        /// <summary>cast.js:571 incaMan(random, style, rank, { design }): a man of Atahualpa's retinue.</summary>
        public BodyInputs IncaMan(Rng random, string style = "unskilled", string rank = "commoner", double? design = null)
        {
            string kind = rank == "noble" ? "incaNoble" : "incaUncu";
            BodyInputs b = VaryCharacter(Preset("contender"), random, "male");
            string name = PickOne(Names("INCA_NAMES", 0), random) + " " + PickOne(Names("INCA_NAMES", 1), random);
            double drawn = design ?? Outfits.RandomDesign(_t, kind, random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", PickOne(new[] { "tan", "medium", "tan" }, random)), ("hairStyle", "cleanShort"), ("hairColor", "#120d0a"), ("facialHair", "none"));
            BodyInputs man = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", kind), ("design", drawn))), ("accessories", new string[0]), ("look", look));
            return BuiltLike(man, PeriodBuild("inca", rank), random);
        }

        /// <summary>cast.js:586 atahualpa(random): the Sapa Inca, unarmed among his lords, as the record has him.</summary>
        public BodyInputs Atahualpa(Rng random)
        {
            DataNode record = _d["ATAHUALPA"];
            BodyInputs man = IncaMan(random, "unskilled", "noble", record["design"].Number());
            BodyInputs his = Carry(man, BodyInputs.JsWith(man));
            his.JsDelete("aptitude");
            return AtWeight(With(his, ("name", "Atahualpa"), ("age", record["age"].Number()), ("heightCm", record["heightCm"].Number()), ("leads", true)), record["weightKg"].Number());
        }

        /// <summary>cast.js:594 hospitaller(random, style, rank): a knight of St John, or one of the Order's sergeants.</summary>
        public BodyInputs Hospitaller(Rng random, string style = "longsword", string rank = "knight")
        {
            bool knightly = rank == "knight";
            BodyInputs b = VaryCharacter(knightly ? (style == "warhammer" ? Preset("warhammer") : Preset("knight")) : Preset("contender"), random, "male");
            string first = knightly ? "Fra" : PickOne(new[] { "Sergeant", "Brother" }, random);
            string given = PickOne(new[] { "Jean", "Gabriele", "Antoine", "Juan", "Thomas", "Pierre", "Andrea", "Nicholas", "Diego", "Louis" }, random);
            string house = PickOne(new[] { "de Lorgue", "Tadini", "de Bidoux", "de Barbaran", "Docwra", "de Grolée", "Martinengo", "Hussey", "de Toledo", "de Morel" }, random);
            string kind = knightly ? "knight" : "footman";
            double design = knightly ? Outfits.RandomDesign(_t, kind, random) : style == "matchlock" ? 1 : 0;
            if (knightly && design == 1) design = 0;          // (in 1522 no harness of 1415)
            BodyInputs soldier = With(b, ("sex", "male"), ("name", first + " " + given + " " + house), ("style", style), ("outfit", Outfit(("kind", kind), ("design", design))), ("accessories", knightly ? new[] { "plume" } : new string[0]));
            return BuiltLike(soldier, PeriodBuild("hospitaller", rank), random);
        }

        /// <summary>cast.js:604 ottomanSoldier(random, style, rank): an azap, a Janissary or a heavy man in mail-and-plate.</summary>
        public BodyInputs OttomanSoldier(Rng random, string style = "yatagan", string rank = "janissary")
        {
            string kind = rank switch { "azap" => "azap", "janissary" => "janissary", "heavy" => "ottomanHeavy", _ => null };
            BodyInputs b = VaryCharacter(rank == "heavy" ? Preset("sipahi") : rank == "azap" ? Preset("azap") : Preset("yatagan"), random, "male");
            string first = PickOne(new[] { "Mehmed", "Ahmed", "Mustafa", "Hasan", "Hüseyin", "Ali", "Yusuf", "İbrahim", "Süleyman", "Osman", "Davud", "İskender" }, random);
            string name = (first + " " + (rank == "janissary" ? PickOne(new[] { "Ağa", "Çavuş", "Bölükbaşı", "" }, random) : "")).Trim();
            double design = Outfits.RandomDesign(_t, kind, random);
            return BuiltLike(With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", kind), ("design", design))), ("accessories", new string[0])), PeriodBuild("ottoman", rank), random);
        }

        /// <summary>cast.js:615 steppeWarrior(random, style, rank, { mounted }): a steppe warrior of the 1200s-1400s.</summary>
        public BodyInputs SteppeWarrior(Rng random, string style = "steppeBow", string rank = "light", bool mounted = false)
        {
            string kind = rank switch { "light" => "steppeLight", "medium" => "steppeMedium", "heavy" => "steppeMedium", _ => null };
            BodyInputs b = VaryCharacter(rank == "heavy" ? Preset("maceShield") : rank == "medium" ? Preset("saberShield") : Preset("steppeBow"), random, "male");
            string name = PickOne(new[] { "Batu", "Bayar", "Ganbold", "Temür", "Toghon", "Bolad", "Arslan", "Esen", "Sübe", "Khasar", "Jochi", "Mönke" }, random);
            double design = Outfits.RandomDesign(_t, kind, random);
            BodyInputs man = BuiltLike(With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", kind), ("design", design))), ("accessories", new string[0])), PeriodBuild("steppe", rank), random);
            return mounted ? Assign(man, "mounted", true) : man;
        }

        /// <summary>cast.js:629 mamluk(random, style, rank, { mounted }): a Mamluk of Qutuz's army at Ain Jalut.</summary>
        public BodyInputs Mamluk(Rng random, string style = "steppeBow", string rank = "trooper", bool mounted = false)
        {
            BodyInputs b = VaryCharacter(Preset("sipahi"), random, "male");
            string name = PickOne(new[] { "Aybak", "Aqtay", "Qalawun", "Sunqur", "Baktut", "Balaban", "Aydamur", "Sanjar", "Kitbugha", "Lajin", "Baydara", "Qutlugh" }, random) + " "
                + PickOne(new[] { "al-Salihi", "al-Muizzi", "al-Bunduqdari", "al-Rumi", "al-Ashqar", "al-Halabi" }, random);
            string skinTone = PickOne(new[] { "lightTan", "lightTan", "light", "medium" }, random);
            string hairColor = PickOne(new[] { "#120d0a", "#2a1a10", "#4a3020" }, random);
            string facialHair = PickOne(new[] { "beard", "mustache", "beard" }, random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", skinTone), ("hairColor", hairColor), ("facialHair", facialHair));
            double design = Math.Floor(random.Next() * 3);
            BodyInputs man = BuiltLike(With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", "ottomanHeavy"), ("design", design))), ("accessories", new string[0]), ("look", look)), PeriodBuild("mamluk", rank), random);
            return mounted ? Assign(man, "mounted", true) : man;
        }

        /// <summary>cast.js:648 hungarian(random, style, rank, { mounted }): a man of Béla IV's army at Mohi, 1241.</summary>
        public BodyInputs Hungarian(Rng random, string style = "spear", string rank = "foot", bool mounted = false)
        {
            bool knightly = rank == "knight";
            BodyInputs b = VaryCharacter(knightly ? Preset("knight") : Preset("contender"), random, "male");
            string kind = knightly ? "templar" : "footman";
            string first = PickOne(Names("HUNGARIAN_NAMES", 0), random);
            string second = PickOne(knightly ? Names("HUNGARIAN_NAMES", 1) : new[] { "Kovács", "Szabó", "Varga", "Molnár", "Takács", "Halász", "Juhász", "Fazekas" }, random);
            string skinTone = PickOne(new[] { "light", "light", "lightTan" }, random);
            string hairColor = PickOne(new[] { "#2a1a10", "#6b4a2a", "#120d0a", "#8a6a3a" }, random);
            string facialHair = PickOne(new[] { "beard", "mustache", "beard", "stubble" }, random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", skinTone), ("hairColor", hairColor), ("facialHair", facialHair));
            double design = knightly ? Num("HUNGARIAN_KNIGHT_DESIGN") : FootOf1200(random);
            BodyInputs man = BuiltLike(With(b, ("sex", "male"), ("name", first + " " + second), ("style", style), ("outfit", Outfit(("kind", kind), ("design", design))), ("accessories", new string[0]), ("look", look)), PeriodBuild("hungarian", rank), random);
            return mounted ? Assign(man, "mounted", true) : man;
        }

        // ---- cast.js:701-783: horsemen, knights and the foot ---------------------------------------------------------------------------------

        /// <summary>cast.js:701 samuraiHorseman(random, side, style): a mounted samurai of one side.</summary>
        public BodyInputs SamuraiHorseman(Rng random, DataNode side, string style = "yari") => With(SengokuWarrior(random, side, style, "samurai"), ("mounted", true));

        /// <summary>cast.js:710 mingHorseman(random, style): a horseman of Li Rusong's Liaodong horse.</summary>
        public BodyInputs MingHorseman(Rng random, string style = "dao")
        {
            const string kind = "mingIronLamellar";
            BodyInputs b = VaryCharacter(Preset("guandao"), random, "male");
            string name = PickOne(new[] { "Li", "Zhang", "Wang", "Zhu", "Ma", "Sun", "Qian", "Xu", "Tang", "Gao", "Shen", "Yu" }, random) + " "
                + PickOne(new[] { "Biao", "Yong", "Zhen", "Hu", "Fei", "Cheng", "Guo", "Kai", "Lei", "Meng", "Tai", "Wei" }, random);
            double design = Outfits.RandomDesign(_t, kind, random);
            BodyInputs soldier = With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", kind), ("design", design), ("horse", "mingBorder"))), ("accessories", new string[0]), ("mounted", true));
            return BuiltLike(soldier, PeriodBuild("ming", "elite"), random);
        }

        /// <summary>
        /// (Unity, the owner's rule 12-23) An army's commander is an officer: a Ming man who leads wears the elite set (mingElite; plum may be his, ArmyThemes), where his men are
        /// regulars or Koxinga's iron men. A man already in an elite kit (mingElite, the Liaodong horse's) is as he was.
        /// </summary>
        public BodyInputs MingCommander(BodyInputs man)
        {
            string kind = man.Outfit?.Kind;
            if (kind == "mingElite" || kind == "mingIronLamellar") return man;
            return With(man, ("outfit", Outfit(("kind", "mingElite"), ("design", 0.0))));
        }

        /// <summary>cast.js:724 conquistadorHorseman(random, style): a Spanish horseman of Cortés's cavalry.</summary>
        public BodyInputs ConquistadorHorseman(Rng random, string style = "lance") => With(EuropeanSoldier(random, "hidalgo"), ("style", style), ("mounted", true));

        /// <summary>cast.js:733 romanHorseman(random, style): a trooper of a Roman auxiliary ala.</summary>
        public BodyInputs RomanHorseman(Rng random, string style = "longsword")
        {
            BodyInputs b = DrilledSoldier(Preset("legionary"), random);
            string name = PickOne(new[] { "Gaius", "Lucius", "Quintus", "Marcus", "Titus", "Aulus" }, random) + " "
                + PickOne(new[] { "Julius Vindex", "Flavius Sabinus", "Ulpius Atto", "Claudius Bato", "Valerius Dacus", "Aelius Verax" }, random);
            double design = Outfits.RandomDesign(_t, "romanAuxiliary", random);
            return Normalise(With(b, ("name", name), ("style", style), ("outfit", Outfit(("kind", "romanAuxiliary"), ("design", design))), ("accessories", new string[0]), ("mounted", true)));
        }

        /// <summary>cast.js:743 hanHorseman(random, style): a Han horseman of the frontier army.</summary>
        public BodyInputs HanHorseman(Rng random, string style = "dao")
        {
            BodyInputs b = DrilledSoldier(Preset("hanCrossbow"), random);
            return Normalise(With(b, ("name", HanName(random)), ("style", style), ("outfit", Outfit(("kind", "hanCavalry"), ("design", 0.0))), ("accessories", new string[0]), ("mounted", true)));
        }

        /// <summary>cast.js:753 hanShieldman(random): a Han dao-and-shield man of the foot.</summary>
        public BodyInputs HanShieldman(Rng random)
        {
            BodyInputs b = DrilledSoldier(Preset("hanCrossbow"), random);
            return Normalise(With(b, ("name", HanName(random)), ("style", "hanDaoShield")));
        }

        /// <summary>cast.js:759 hanName(random).</summary>
        private static string HanName(Rng random) =>
            PickOne(new[] { "Li", "Zhao", "Han", "Gongsun", "Lu", "Cheng", "Su", "Wei" }, random) + " " + PickOne(new[] { "Guang", "Qing", "Chong", "Ping", "Gan", "Jian", "Bo", "Xiang" }, random);

        /// <summary>cast.js:764 nobleKnight(random, style): a noble knight in full plate, named for his rank and house.</summary>
        public BodyInputs NobleKnight(Rng random, string style = "longsword", string year = null)
        {
            BodyInputs b = VaryCharacter(style == "warhammer" ? Preset("warhammer") : Preset("knight"), random, "male");
            string title = PickOne(new[] { "Sir", "Sir", "Lord" }, random);
            string house = PickOne(new[] { "de Beauchamp", "de Courtenay", "de Mowbray", "Montagu", "de Vere", "Fitzalan", "Percy", "Neville", "de Clifford", "Holland" }, random);
            string first = PickOne(new[] { "Thomas", "John", "William", "Hugh", "Robert", "Richard", "Ralph", "Guy", "Henry", "Walter" }, random);
            double design = year == "1351" ? 15 + Math.Floor(random.Next() * 3) : year == "1381" ? HarnessOf1381(random) : year == "1415" ? 10 : Outfits.RandomDesign(_t, "knight", random);
            return Normalise(With(b, ("sex", "male"), ("name", title + " " + first + " " + house), ("style", style), ("outfit", Outfit(("kind", "knight"), ("design", design))), ("accessories", new[] { "plume" })));
        }

        /// <summary>The knights of 1381: bascinet and mail, bare or in a jupon, or a breast covered in cloth (designs 8, 9, 11); never the white harness, nor the plate of 1480. Those of 1351 have the covered breast and a bascinet without the pointed visor (15 to 17): the breast follows a piece of about 1400 and is still some decades late for them, the nearest the wardrobe has.</summary>
        private static double HarnessOf1381(Rng random) => new[] { 8.0, 9.0, 11.0 }[(int)Math.Floor(random.Next() * 3)];

        /// <summary>cast.js:773 mountedKnight(random, style): a noble knight on his destrier.</summary>
        public BodyInputs MountedKnight(Rng random, string style = "longsword", string year = null) => With(NobleKnight(random, style, year), ("mounted", true));

        /// <summary>cast.js:778 footSoldier(random, style): a foot soldier in whatever armour he has.</summary>
        public BodyInputs FootSoldier(Rng random, string style = "spear")
        {
            BodyInputs b = BuiltLike(VaryCharacter(Preset("contender"), random, "male"), PeriodBuild("french", "foot"), random);
            string name = PickOne(new[] { "Will", "Tom", "Jack", "Rob", "Hal", "Ned", "Wat", "Dick" }, random) + " " + PickOne(new[] { "Archer", "Baker", "Cotton", "Fowler", "Mason", "Ward", "Turner", "Webb" }, random);
            double design = Outfits.RandomDesign(_t, "footman", random);
            return Normalise(With(b, ("sex", "male"), ("name", name), ("style", style), ("outfit", Outfit(("kind", "footman"), ("design", design))), ("accessories", new string[0])));
        }
    }
}
