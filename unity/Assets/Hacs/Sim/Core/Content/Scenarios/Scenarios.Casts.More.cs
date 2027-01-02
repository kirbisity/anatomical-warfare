// src/scenarios.js (slice B6b): the seventeen levels' code B6a left, each level's `cast` (and its wings' `cast`) line for line, every draw in the
// source's order (Scenarios.Casts.cs registers the first sixteen; Casts() calls this for the rest): agincourt, ainJalut, byeokjegwan, cajamarca,
// cerignola, malta, mohi, nanjing, otumba, pavia, qiJiguang, rhodes, ronin47, sarhu, tumu, wokou, zeelandia. The makers are Cast.Makers.cs's and
// Cast.Peoples.cs's (cast.js); the tables are ScenariosTables.g.cs's (gen-scenarios.mjs). pinNamedSides is LevelCast's wrapper (:2759).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed partial class Scenarios
    {
        /// <summary>`company({ [style]: count }, make)` for one style.</summary>
        private static List<BodyInputs> CompanyOf(string style, DataNode count, Func<string, BodyInputs> make)
        {
            var men = new List<BodyInputs>();
            for (int index = 0; index < count.Number(); index += 1) men.Add(make(style));
            return men;
        }

        /// <summary>`[...a, ...b, ...c]`.</summary>
        private static List<BodyInputs> Join(params List<BodyInputs>[] lists)
        {
            var joined = new List<BodyInputs>();
            for (int i = 0; i < lists.Length; i++) joined.AddRange(lists[i]);
            return joined;
        }

        /// <summary>:1735 steppeRiders(random, ranks): each rank's riders, mounted, in the ranks' order.</summary>
        private List<BodyInputs> SteppeRiders(Rng random, DataNode ranks)
        {
            var riders = new List<BodyInputs>();
            foreach (KeyValuePair<string, DataNode> rank in ranks.Members) riders.AddRange(Company(rank.Value, style => _cast.SteppeWarrior(random, style, rank.Key, true))); // js-for-of (Object.entries(...).flatMap)
            return riders;
        }

        /// <summary>:377 wokouRaiders(random, mix): the Japanese first (the rōnin spread evenly along the first rank), then the Chinese.</summary>
        private List<BodyInputs> WokouRaiders(Rng random, DataNode mix)
        {
            CastMakers c = _cast;
            List<BodyInputs> ronin = Company(mix["ronin"], style => c.RoninWarrior(random, style));
            List<BodyInputs> japanese = Company(mix["samurai"], style =>
            {
                BodyInputs man = c.WokouSamurai(random, style);
                return mix.Has("bareHead") && mix["bareHead"].Bool() ? c.With(man, ("outfit", BodyOutfit.JsWith(man.Outfit, ("bareHead", true)))) : man;
            });
            double every = _d["WOKOU_RAIDERS_ORDER"]["perRow"].Number() / ronin.Count;
            for (int index = 0; index < ronin.Count; index++)
                japanese.Insert((int)Js.Min(japanese.Count, Math.Floor(index * every + every / 2)), ronin[index]); // splice(at, 0, man)
            return Join(japanese, Company(mix["chinese"], style => c.WokouRaider(random, style, "chinese")));
        }

        /// <summary>:513 qiArmy(random, { weapons }).men: Qi's squads, each man in the squad's order.</summary>
        private List<BodyInputs> QiArmy(Rng random, bool weapons)
        {
            DataNode qi = _d["QI"];
            string[] unarmed = CastMakers.Strings(_d["QI_UNARMED_MIX"]);
            var men = new List<BodyInputs>();
            for (int squad = 0; squad < qi["squads"].Number(); squad += 1)
            {
                int index = 0;
                foreach (DataNode member in qi["squad"].Items) // js-for-of (QI.squad.entries())
                {
                    men.Add(_cast.MingSoldier(random, weapons ? member[0].Text() : unarmed[index], "eliteInfantry", _d["MING_PEOPLE"]["qi"].Text(), qi["design"]["eliteInfantry"].Number()));
                    index += 1;
                }
            }
            return men;
        }

        /// <summary>The ranks of a table of ranks, each rank's men by `make(style, rank)`, in the ranks' order (`Object.entries(ranks).flatMap(([rank, styles]) => company(styles, ...))`).</summary>
        private static List<BodyInputs> Ranks(DataNode ranks, Func<string, string, BodyInputs> make, string except = null)
        {
            var men = new List<BodyInputs>();
            foreach (KeyValuePair<string, DataNode> rank in ranks.Members) // js-for-of
            {
                if (rank.Key == except) continue;
                men.AddRange(Company(rank.Value, style => make(style, rank.Key)));
            }
            return men;
        }

        private List<BodyInputs> OttomanWave(Rng random, DataNode wave) => Join(
            Company(wave["heavy"], style => _cast.OttomanSoldier(random, style, "heavy")),
            Company(wave["janissary"], style => _cast.OttomanSoldier(random, style, "janissary")),
            Company(wave["azap"], style => _cast.OttomanSoldier(random, style, "azap")));

        /// <summary>
        /// One of `men` named as the commander who led that day (he `leads`: his side's general). His kit is his unit's. Where the day's commander is not known he has a plain title and no name.
        /// </summary>
        private void Led(List<BodyInputs> men, int index, string name, double? age = null)
        {
            BodyInputs man = _cast.With(men[index], ("name", name), ("leads", true));
            men[index] = age == null ? man : _cast.With(man, ("age", age.Value));
        }

        /// <summary>One of Gough's men as an officer: the sword and no musket, in an officer's red coat (`design`, outfits.json lineInfantry: no crossbelts, a crimson sash round the waist, epaulettes; 6 a general's, blue facings and the peaked undress cap, 7 a company officer's, buff facings and the shako).</summary>
        private BodyInputs RedcoatOfficer(BodyInputs man, double design) =>
            _cast.With(man, ("style", "saber"), ("outfit", BodyOutfit.JsWith(man.Outfit, ("design", design))));

        /// <summary>Sekigahara's two armies under the men whose armies they were: each the first of his samurai.</summary>
        private CastSides SekigaharaLed(List<BodyInputs> east, List<BodyInputs> west)
        {
            Led(east, 0, "Tokugawa Ieyasu", 57);
            Led(west, 0, "Ishida Mitsunari", 40);
            return CastSides.Of(east, west);
        }

        private void CastsMore()
        {
            CastMakers c = _cast;

            // :1219 agincourt.cast (AGINCOURT_LEVEL)
            // Its mud (scenarios.json AGINCOURT.mud and works.soft, softground.json ploughed-mud): the reference man sinks 0.26 m, nobody past 0.5. What the half metre rests on: the chronicles
            // describe ground already ruined before the French foot crossed it, by the night's rain and by horses, and men sunk in it to the knee (the monk of Saint-Denis). A plough alone goes
            // 0.15-0.25 m down to its pan. A pan at 0.25 m was tried (branch arrow-mud) and gave the French more of the battles; who wins was not a reason for either number.
            // Open: wet clay losing its strength as it is kneaded is not reckoned; how strong the pan was in 1415 is not known; the thousands who trod the field are not among our men.
            DataNode agincourt = _d["AGINCOURT"];
            _levelCasts["agincourt"] = random =>
            {
                DataNode french = agincourt["french"];
                int lances = 0;
                // (The best harness to the first of each company, its front and its leaders, the poorer behind, every other older one under a jupon: Cast.Peoples.cs InHarness has what it rests on.)
                Func<string, BodyInputs> Dealt(DataNode side, string company, Func<string, string, bool, BodyInputs> make)
                {
                    double men = Total(side[company]);
                    int at = 0, older = 0;
                    return style =>
                    {
                        // (The harness whose share of the company, counted from the front, his place falls in.)
                        double place = (at++ + 0.5) / men, upTo = 0;
                        string worn = null;
                        foreach (var share in side["harness"][company].Members) // js-for-of
                        {
                            worn = share.Key;
                            upTo += share.Value.Number();
                            if (place < upTo) break;
                        }
                        return make(style, worn, worn == "older" && older++ % 2 == 1);
                    };
                }
                List<BodyInputs> red = Join(
                    Company(french["foot"], Dealt(french, "foot", (style, harness, jupon) => c.FrenchKnight(random, style, false, harness, jupon))),
                    Company(french["retinue"], style => c.FrenchFoot(random, style, "1415")),
                    CompanyOf("crossbow", french["crossbow"], style => c.FrenchFoot(random, style, "1415")),
                    Company(french["horse"], Dealt(french, "horse", (style, harness, jupon) =>
                    {
                        // (Their horses: a chanfron and a trapper, the sets' own; the first of the company, `peytral` of it, a leather peytral besides. No full bard of steel is known before about
                        // 1450. Keegan has these horses armoured on the head alone, others on head and breast; no chronicle read here says which. The share is OUR JUDGEMENT.)
                        BodyInputs rider = c.FrenchKnight(random, style, true, harness, jupon);
                        return (lances++ + 0.5) / Total(french["horse"]) < french["peytral"].Number() ? c.With(rider, ("outfit", BodyOutfit.JsWith(rider.Outfit, ("barding", "peytral")))) : rider;
                    })));
                // :1117 agincourtArchers: the longbow, a share with the lead maul at the belt, the rest the falchion.
                DataNode english = agincourt["english"];
                List<BodyInputs> archers = CompanyOf("longbow", english["archer"], style => c.EnglishArcher(random, style));
                for (int index = 0; index < archers.Count; index++)
                    if (index % english["maulEvery"].Number() < english["maul"].Number()) archers[index] = c.With(archers[index], ("arms", c.ArmsOf("maul")));
                List<BodyInputs> blue = Join(archers, Company(english["men"], Dealt(english, "men", (style, harness, jupon) => c.EnglishManAtArms(random, style, harness, jupon))));
                // (The constable of France, in the van on foot, killed there; the king among his men-at-arms.)
                Led(red, 0, "Charles d'Albret", 46);
                Led(blue, archers.Count, "Henry V", 29);
                // (The French names are dealt, and the constable's own among them: another of his house then, not a second of him.)
                for (int i = 1; i < red.Count; i++) if (red[i].Name.EndsWith(" Charles d'Albret", StringComparison.Ordinal)) red[i] = c.With(red[i], ("name", red[i].Name.Replace("Charles", "Louis")));
                return CastSides.Of(red, blue);
            };

            // :1241 cerignola.cast (CERIGNOLA_LEVEL)
            DataNode cerignola = _d["CERIGNOLA"];
            _levelCasts["cerignola"] = random =>
            {
                DataNode french = cerignola["french"], spanish = cerignola["spanish"];
                List<BodyInputs> red = Join(
                    CompanyOf("pike", french["swiss"], style => c.Pikeman(random, "swiss", style)),
                    CompanyOf("crossbow", french["crossbow"], style => c.FrenchFoot(random, style, "1503")),
                    CompanyOf("lance", french["gendarme"], style => c.FrenchKnight(random, style, true)));
                List<BodyInputs> blue = Join(
                    CompanyOf("pike", spanish["pike"], style => c.Pikeman(random, "landsknecht", style)),
                    CompanyOf("rodelero", spanish["rodelero"], type => c.EuropeanSoldier(random, type)),
                    CompanyOf("arquebusier", spanish["arquebusier"], type => c.EuropeanSoldier(random, type)));
                // (Nemours rode with the gendarmes and was shot before the ditch; the Great Captain with the men of Spain, behind the guns, not among the hired pikes on the bank.)
                Led(red, red.FindIndex(man => man.Mounted == true), "Louis d'Armagnac, Duke of Nemours", 30);
                Led(blue, (int)spanish["pike"].Number(), "Gonzalo Fernández de Córdoba", 49);
                // (In harness, sword in hand: the sallet and bevor of about 1480, the nearest the wardrobe has to a captain's of 1503.)
                int captain = (int)spanish["pike"].Number();
                blue[captain] = c.With(blue[captain], ("style", "espada"), ("outfit", BodyOutfit.JsLiteral(("kind", "knight"), ("design", 0.0))));
                return CastSides.Of(red, blue);
            };

            // :1366 byeokjegwan.cast (BYEOKJEGWAN_LEVEL)
            DataNode byeokjegwan = _d["BYEOKJEGWAN"];
            _levelCasts["byeokjegwan"] = random =>
            {
                List<BodyInputs> red = Join(
                    Company(byeokjegwan["ming"]["mounted"], style => c.MingHorseman(random, style)),
                    Company(byeokjegwan["ming"]["foot"], style => c.With(c.MingHorseman(random, style), ("mounted", false))));
                red[0] = c.With(c.MingCommander(red[0]), ("name", "Li Rusong"), ("age", 44.0), ("leads", true));
                // :1361 byeokjegwanJapanese(random): the van, then each hillside's body.
                List<BodyInputs> Body(DataNode ranks) => ShootersBehind(Ranks(ranks, (style, rank) => c.SengokuWarrior(random, _d["BYEOKJEGWAN_COLOURS"], style, rank)));
                List<BodyInputs> van = Body(byeokjegwan["van"]);
                List<BodyInputs> hillA = Body(byeokjegwan["flank"]);
                List<BodyInputs> hillB = Body(byeokjegwan["flank"]);
                van[0] = c.With(van[0], ("name", "Tachibana Muneshige"));
                // (He stands behind his hillside's two ranks, as the commander of a body does: formation.blue.layout's nineteenth place.)
                hillA[0] = c.With(hillA[0], ("name", "Kobayakawa Takakage"), ("age", 60.0), ("leads", true));
                return CastSides.Of(red, Join(van, hillA, hillB));
            };

            // :1423 ronin47.cast (RONIN47_LEVEL)
            DataNode ronin47 = _d["RONIN47"];
            _levelCasts["ronin47"] = random =>
            {
                List<BodyInputs> front = Company(ronin47["front"], style => c.EdoSamurai(random, style, "ako"));
                List<BodyInputs> back = Company(ronin47["back"], style => c.EdoSamurai(random, style, "ako"));
                front[0] = c.With(front[0], ("name", "Ōishi Kuranosuke"), ("age", 44.0), ("leads", true));
                back[0] = c.With(back[0], ("name", "Ōishi Chikara"), ("age", 15.0));
                List<BodyInputs> household = Company(ronin47["household"], style => c.EdoSamurai(random, style, "retainer"));
                household[0] = c.With(household[0], ("name", "Kobayashi Heihachirō"), ("leads", true));
                return CastSides.Of(Join(front, back), household);
            };

            // :1740 mohi.cast, mohiSides(random)
            DataNode mohi = _d["MOHI"];
            _levelCasts["mohi"] = random =>
            {
                List<BodyInputs> knights = Company(mohi["hungary"]["knight"], style => c.Hungarian(random, style, "knight", true));
                knights[0] = c.With(knights[0], ("name", "Béla IV"), ("age", 34.0), ("leads", true));
                knights[1] = c.With(knights[1], ("name", "Koloman of Galicia"), ("age", 33.0));
                knights[2] = c.With(knights[2], ("name", "Ugrin Csák"));
                List<BodyInputs> foot = ShootersBehind(Company(mohi["hungary"]["foot"], style => c.Hungarian(random, style, "foot", false)));
                List<BodyInputs> mongols = SteppeRiders(random, mohi["mongols"]);
                int heavy = mongols.Count - (int)Total(mohi["mongols"]["heavy"]);
                mongols[heavy] = c.With(mongols[heavy], ("name", "Batu"), ("age", 34.0), ("leads", true));
                mongols[heavy + 1] = c.With(mongols[heavy + 1], ("name", "Subutai"), ("age", 65.0));
                return CastSides.Of(Join(foot, knights), mongols);
            };

            // :1754 ainJalut.cast, ainJalutSides(random)
            DataNode ainJalut = _d["AIN_JALUT"];
            _levelCasts["ainJalut"] = random =>
            {
                List<BodyInputs> mamluks = Ranks(ainJalut["mamluks"], (style, rank) => c.Mamluk(random, style, rank, true));
                int emirs = mamluks.Count - (int)Total(ainJalut["mamluks"]["emir"]);
                mamluks[emirs] = c.With(mamluks[emirs], ("name", "Qutuz"), ("leads", true));
                mamluks[emirs + 1] = c.With(mamluks[emirs + 1], ("name", "Baybars"), ("age", 37.0));
                List<BodyInputs> auxiliaries = Company(ainJalut["auxiliaries"], style => c.SteppeWarrior(random, style, "light", true));
                List<BodyInputs> mongols = SteppeRiders(random, ainJalut["mongols"]);
                mongols[mongols.Count - 1] = c.With(mongols[mongols.Count - 1], ("name", "Kitbuqa"), ("leads", true));
                return CastSides.Of(Join(mamluks, auxiliaries), mongols);
            };

            // :1766 tumu.cast, tumuSides(random)
            DataNode tumu = _d["TUMU"];
            _levelCasts["tumu"] = random =>
            {
                // (every second regular in the laced iron coat of the old pattern, TUMU.laced: an inference, its grounds and its gaps in the note there. Given him after he is made, so no draw of the cast moves)
                DataNode laced = tumu["laced"];
                int regulars = 0;
                List<BodyInputs> ming = Ranks(tumu["ming"], (style, rank) =>
                {
                    BodyInputs man = c.MingSoldier(random, style, rank, "ming");
                    return rank == "brigandine" && ++regulars % (int)laced["every"].Number() == 0 ? c.With(man, ("outfit", BodyOutfit.JsWith(man.Outfit, ("design", laced["design"].Number())))) : man;
                }, "horse");
                ming[0] = c.With(c.MingCommander(ming[0]), ("name", "Zhu Qizhen, the Zhengtong Emperor"), ("age", 21.0), ("leads", true));
                ming[1] = c.With(ming[1], ("name", "Wang Zhen"), ("age", 49.0));
                ming[2] = c.With(ming[2], ("name", "Fan Zhong"));
                List<BodyInputs> oirats = SteppeRiders(random, tumu["oirats"]);
                oirats[oirats.Count - 1] = c.With(oirats[oirats.Count - 1], ("name", "Esen Taishi"), ("age", 42.0), ("leads", true));
                return CastSides.Of(Join(ming, Company(tumu["ming"]["horse"], style => c.MingHorseman(random, style))), oirats);
            };

            // :1997 pavia.cast (PAVIA_LEVEL)
            DataNode pavia = _d["PAVIA"];
            _levelCasts["pavia"] = random =>
            {
                List<BodyInputs> gendarmes = Company(pavia["french"]["gendarme"], style => c.FrenchKnight(random, style, true));
                // Francis I, thirty, 'a head taller than the rest'.
                gendarmes.Insert(0, c.With(c.FrenchKnight(random, "lance", true), ("name", "Francis I"), ("age", 30.0), ("heightCm", 190.0), ("leads", true)));
                List<BodyInputs> horse = Company(pavia["imperial"]["horse"], style => c.ConquistadorHorseman(random, style));
                horse.Insert(0, c.With(c.ConquistadorHorseman(random, "lance"), ("name", "Charles de Lannoy"), ("age", 38.0), ("leads", true)));
                List<BodyInputs> landsknechts = Join(Company(pavia["imperial"]["doppelsoeldner"], style => c.Landsknecht(random, style)), Company(pavia["imperial"]["pike"], style => c.Landsknecht(random, style)));
                landsknechts[7] = c.With(landsknechts[7], ("name", "Georg von Frundsberg"), ("age", 51.0));
                List<BodyInputs> red = Join(
                    Company(pavia["french"]["swiss"], style => c.FrenchPike(random, style, "swiss")),
                    Company(pavia["french"]["blackBand"], style => c.FrenchPike(random, style, "blackBand")),
                    gendarmes);
                List<BodyInputs> blue = Join(landsknechts, CompanyOf("arquebusier", pavia["imperial"]["arquebusier"], type => c.EuropeanSoldier(random, type)), horse);
                return CastSides.Of(red, blue);
            };

            // :2053 otumba.cast (OTUMBA_LEVEL)
            DataNode otumba = _d["OTUMBA"];
            _levelCasts["otumba"] = random =>
            {
                List<BodyInputs> horse = Company(otumba["spanish"]["horse"], style => c.ConquistadorHorseman(random, style));
                string[] names = { "Gonzalo de Sandoval", "Cristóbal de Olid", "Pedro de Alvarado", "Juan de Salamanca" };
                for (int index = 0; index < names.Length; index++) horse[index] = c.With(horse[index], ("name", names[index]));
                horse.Insert(0, c.With(c.ConquistadorHorseman(random, "lance"), ("name", "Hernán Cortés"), ("age", 35.0), ("leads", true)));
                var spaniards = new List<BodyInputs>();
                spaniards.AddRange(CompanyOf("rodelero", otumba["spanish"]["rodelero"], type => c.EuropeanSoldier(random, type)));
                spaniards.AddRange(CompanyOf("hidalgo", otumba["spanish"]["hidalgo"], type => c.EuropeanSoldier(random, type)));
                spaniards.AddRange(CompanyOf("arquebusier", otumba["spanish"]["arquebusier"], type => c.EuropeanSoldier(random, type)));
                List<BodyInputs> warriors = Ranks(otumba["mexica"], (style, rank) => c.OtumbaWarrior(random, style, rank));
                // The cihuacoatl in his eagle's suit, behind the press among the orders (the last of the cast: the rearmost rank).
                BodyInputs cihuacoatl = c.With(c.OtumbaWarrior(random, "macuahuitl", "elite"), ("name", "Matlatzincatzin"), ("age", 45.0), ("leads", true));
                cihuacoatl = c.With(cihuacoatl, ("outfit", BodyOutfit.JsWith(cihuacoatl.Outfit, ("design", 1.0))));
                List<BodyInputs> red = Join(spaniards, Company(otumba["tlaxcalans"], style => c.OtumbaWarrior(random, style, "tlaxcalan")), horse);
                List<BodyInputs> blue = Join(warriors, new List<BodyInputs> { cihuacoatl });
                return CastSides.Of(red, blue);
            };

            // :2263 malta.cast (MALTA_LEVEL)
            DataNode malta = _d["MALTA"];
            _levelCasts["malta"] = random =>
            {
                List<BodyInputs> knights = Company(malta["order"]["knight"], style => c.Hospitaller(random, style, "knight"));
                knights[0] = c.With(knights[0], ("name", "Jean de Valette"), ("age", 70.0), ("leads", true));
                List<BodyInputs> spanish = Company(malta["spanish"], type => c.EuropeanSoldier(random, type));
                List<BodyInputs> red = ShootersBehind(Join(knights, Company(malta["order"]["sergeant"], style => c.Hospitaller(random, style, "sergeant")), spanish, Company(malta["maltese"], style => c.MalteseMan(random, style))));
                List<BodyInputs> blue = ShootersBehind(OttomanWave(random, malta["ottomans"]));
                Led(blue, 0, "Mustafa Pasha"); // (the army's commander, whose assault this was; the first of the heavy men)
                return CastSides.Of(red, blue);
            };

            // :2654 rhodes.cast
            DataNode rhodes = _d["RHODES"];
            _levelCasts["rhodes"] = random =>
            {
                List<BodyInputs> red = ShootersBehind(Join(
                    Company(rhodes["hospitallers"]["knight"], style => c.Hospitaller(random, style, "knight")),
                    Company(rhodes["hospitallers"]["sergeant"], style => c.Hospitaller(random, style, "sergeant"))));
                List<BodyInputs> blue = ShootersBehind(OttomanWave(random, rhodes["ottomans"]));
                // (The Grand Master, who fought at the breaches; the vizier who commanded the army until this assault failed.)
                Led(red, 0, "Philippe Villiers de L'Isle-Adam", 58);
                Led(blue, 0, "Çoban Mustafa Pasha");
                return CastSides.Of(red, blue);
            };

            // :2556 sarhu.cast, sarhuSides(random)
            DataNode sarhu = _d["SARHU"];
            _levelCasts["sarhu"] = random =>
            {
                var ming = new List<BodyInputs>();
                foreach (KeyValuePair<string, DataNode> rank in sarhu["ming"].Members) // js-for-of
                    ming.AddRange(Company(rank.Value, style => c.MingSoldier(random, style, rank.Key, "ming")));
                List<BodyInputs> banners = ShootersBehind(Company(sarhu["banners"], style => c.Bannerman(random, style)));
                List<BodyInputs> red = ShootersBehind(ming);
                red[0] = c.With(c.MingCommander(red[0]), ("name", "Du Song"), ("leads", true));
                // Nurhaci under his own banner, the Plain Yellow (the kit's first design), sixty that spring.
                banners[0] = c.With(c.Bannerman(random, banners[0].Style, "banner", 0.0), ("name", "Nurhaci"), ("age", 60.0), ("leads", true));
                return CastSides.Of(red, banners);
            };
            // :2561 sarhu.wings.cast
            _wingsCasts["sarhu"] = (random, sides) =>
            {
                List<BodyInputs> bayara = Company(sarhu["bayara"], style => c.Bannerman(random, style, "bayara", null, true));
                bayara[0] = c.With(bayara[0], ("name", "Yangguri"));
                return CastSides.Of(sides["red"], Join(sides["blue"], bayara));
            };

            // :2628 nanjing.cast, nanjingSides(random)
            DataNode nanjing = _d["NANJING"];
            _levelCasts["nanjing"] = random =>
            {
                var army = new List<BodyInputs>();
                foreach (KeyValuePair<string, DataNode> rank in nanjing["koxinga"].Members) // js-for-of
                    army.AddRange(Company(rank.Value, style => c.MingSoldier(random, style, rank.Key, "mingSouth")));
                List<BodyInputs> red = ShootersBehind(army);
                red[0] = c.With(c.MingCommander(red[0]), ("name", "Gan Hui"), ("leads", true));
                List<BodyInputs> banners = ShootersBehind(Company(nanjing["banners"], style => c.Bannerman(random, style)));
                Led(banners, 0, "Kakamu"); // (the Manchu commander of the city's garrison)
                return CastSides.Of(red, banners);
            };
            // :2633 nanjing.wings.cast
            _wingsCasts["nanjing"] = (random, sides) => CastSides.Of(sides["red"], Join(sides["blue"], Company(nanjing["bayara"], style => c.Bannerman(random, style, "bayara", null, true))));

            // :2598 zeelandia.cast
            DataNode zeelandia = _d["ZEELANDIA"];
            _levelCasts["zeelandia"] = random =>
            {
                DataNode army = zeelandia["koxinga"];
                // The iron men (OUTFITS ironMan): the long zhanmadao, or the dao behind the great rattan shield.
                List<BodyInputs> ironMen = Company(army["ironMan"], style => c.MingSoldier(random, style, "ironMan", "mingSouth"));
                List<BodyInputs> regulars = Company(army["brigandine"], style => c.MingSoldier(random, style, "brigandine", "mingSouth"));
                List<BodyInputs> lamellar = Company(army["lamellar"], style =>
                {
                    double design = 3 + Math.Floor(random.Next() * 2); // (the argument's draw comes before the maker's)
                    return c.MingSoldier(random, style, "brigandine", "mingSouth", design);
                });
                List<BodyInputs> garrison = Company(army["garrison"], style => c.MingSoldier(random, style, "garrison", "mingSouth"));
                List<BodyInputs> red = ShootersBehind(Company(zeelandia["dutch"], type => c.EuropeanSoldier(random, type)));
                List<BodyInputs> blue = ShootersBehind(Join(ironMen, regulars, lamellar, garrison, Company(army["ronin"], style => c.RoninWarrior(random, style))));
                // (Baxemboy: Captain Pedel led the Company's men out and fell there; Chen Ze led Koxinga's men on that sand (as roster.js has it), Koxinga himself was not on it.)
                Led(red, red.FindIndex(man => man.Style == "espada"), "Thomas Pedel");
                Led(blue, 0, "Chen Ze");
                return CastSides.Of(red, blue);
            };

            // :2673 wokou.cast
            DataNode wokou = _d["WOKOU"];
            _levelCasts["wokou"] = random =>
            {
                List<BodyInputs> red = WokouRaiders(random, wokou["raid"]);
                Led(red, red.FindIndex(man => man.Style == "katana"), "Wokou captain"); // (no leader of this raid is known: a title)
                List<BodyInputs> blue = ShootersBehind(Join(
                    Company(wokou["garrison"]["brigandine"], style => c.MingSoldier(random, style, "brigandine", "mingCoast", wokou["design"]["brigandine"].Number())),
                    Company(wokou["garrison"]["garrison"], style => c.MingSoldier(random, style, "garrison", "mingCoast", wokou["design"]["garrison"].Number()))));
                Led(blue, 0, "Garrison commander"); // (nor of the town's garrison; one of its two regulars in brigandine)
                return CastSides.Of(red, blue);
            };

            // (His breastwork, scenarios.json SCENARIOS.qiJiguang.arena.works (owner, 12-23, in the place of the web's ditch across the square). What it rests on:
            // - Attested: his Jixiao xinshu has a camp's wall raised and its ditch dug as part of the drill, by the men with spades and hoes (scroll 8), and each squad stand two lengths of
            //   cloth wall 4 chi high (about 1.2 to 1.3 m) and 15 chi long before it, painted as brick, to fire from behind (scroll 15). Rammed earth between boards was the common way of building.
            // - Our judgement: that a few such lengths would be rammed of earth in a town's square, their number, their 1.05 to 1.12 m by 0.7 m and their places: found in no source. The height is
            //   the cloth wall's; earth-filled baskets as a breastwork are attested for him nowhere we could read, so the baskets are only what the earth was carried in.)
            // :556 qiJiguang.cast (qiJiguangLevel(), weapons)
            _levelCasts["qiJiguang"] = random =>
            {
                List<BodyInputs> red = WokouRaiders(random, wokou["band"]);
                Led(red, red.FindIndex(man => man.Style == "katana"), "Wokou captain");
                List<BodyInputs> blue = QiArmy(random, true);
                int general = blue.FindIndex(man => man.Style == "dao"); // (where a squad's leader stands, at its back)
                Led(blue, general, "Qi Jiguang", 33);
                blue[general] = c.MingCommander(blue[general]);
                return CastSides.Of(red, blue);
            };

            // :2584 cajamarca.cast
            DataNode cajamarca = _d["CAJAMARCA"];
            _levelCasts["cajamarca"] = random =>
            {
                // :300 cajamarcaSpaniards(random): Pizarro's men, in CAJAMARCA.spanish's order, each by name; Pizarro (about fifty-four) leads.
                var spaniards = new List<BodyInputs>();
                foreach (DataNode row in cajamarca["spanish"].Items) // js-for-of (.map)
                {
                    string type = row[0].Text();
                    BodyInputs man = type == "horse" ? c.ConquistadorHorseman(random, row[1].Text()) : c.EuropeanSoldier(random, type);
                    string name = row[3].Text();
                    spaniards.Add(name == "Francisco Pizarro" ? c.With(man, ("name", name), ("age", 54.0), ("leads", true)) : c.With(man, ("name", name)));
                }
                // :291 cajamarcaInca(random): Atahualpa's retinue in order from the middle out.
                DataNode inca = cajamarca["inca"];
                List<BodyInputs> lords = Company(inca["noble"], style => c.IncaMan(random, style, "noble"));
                List<BodyInputs> unarmed = CompanyOf("unskilled", inca["commoner"]["unskilled"], style => c.IncaMan(random, style, "commoner"));
                List<BodyInputs> armed = CompanyOf("champi", inca["commoner"]["champi"], style => c.IncaMan(random, style, "commoner"));
                var commons = new List<BodyInputs>();
                double champiEvery = cajamarca["champiEvery"].Number();
                while (unarmed.Count > 0 || armed.Count > 0)
                {
                    BodyInputs next;
                    if (commons.Count % champiEvery == 1 && armed.Count > 0) { next = armed[0]; armed.RemoveAt(0); }
                    else if (unarmed.Count > 0) { next = unarmed[0]; unarmed.RemoveAt(0); }
                    else { next = armed[0]; armed.RemoveAt(0); }
                    commons.Add(next);
                }
                var retinue = new List<BodyInputs> { c.Atahualpa(random) };
                retinue.AddRange(lords);
                retinue.AddRange(commons);
                return CastSides.Of(spaniards, retinue);
            };
        }
    }
}
