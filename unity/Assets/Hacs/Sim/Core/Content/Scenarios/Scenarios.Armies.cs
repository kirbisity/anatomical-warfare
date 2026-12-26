// src/scenarios.js (slice B6c): ARMIES' ranks' `make(random, style)` (scenarios.js:748-935 and the armies added after, :1507 :1647 :1861
// :1894 :2072 :2280 :2800), each the source's closure line for line over the cast.js makers (Cast.Makers.cs, Cast.Peoples.cs) and the levels'
// own tables (ScenariosTables: SEKIGAHARA_EAST, WOKOU.design ...). The ranks' data (label, kinds, styles, weights, mounted, designs, same) is
// ARMIES' own in ScenariosTables; ScenariosTables.Functions lists every `make` path, and every one is ported here (RankMakesTests holds them one
// to one). `{ ...man }` spreads carry the man's unit mean (Cast.With), as the source's spreads carry its symbol key.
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
        private OrderedMap<string, Func<Rng, string, BodyInputs>> _rankMakes;

        /// <summary>ARMIES (scenarios.js:748 and the `Object.assign(ARMIES, ...)` after it), as the module holds it once loaded.</summary>
        public DataNode Armies => _d["ARMIES"];

        /// <summary>`ARMIES[army]?.ranks[rank]`: the rank's data, null where the army or the rank is none.</summary>
        public DataNode RankOf(string army, string rank)
        {
            if (army == null || !Armies.Has(army)) return null;
            DataNode ranks = Armies[army]["ranks"];
            return rank != null && ranks.Has(rank) ? ranks[rank] : null;
        }

        /// <summary>`ARMIES[army].ranks[rank].make(random, style)`: a man of the rank in the style.</summary>
        public BodyInputs RankMake(string army, string rank, Rng random, string style)
        {
            _rankMakes ??= RankMakes();
            if (!_rankMakes.TryGetValue(army + "." + rank, out Func<Rng, string, BodyInputs> make))
                throw new NotPortedException("scenarios.js ARMIES." + army + ".ranks." + rank + ".make (B6c: not ported)");
            return make(random, style);
        }

        /// <summary>The ported `make` paths (`ARMIES.army.ranks.rank.make`), in the order they are registered.</summary>
        public List<string> RankMakePaths()
        {
            _rankMakes ??= RankMakes();
            var paths = new List<string>();
            foreach (KeyValuePair<string, Func<Rng, string, BodyInputs>> made in _rankMakes) // js-for-of (the ported list)
            {
                string[] parts = made.Key.Split('.');
                paths.Add("ARMIES." + parts[0] + ".ranks." + parts[1] + ".make");
            }
            return paths;
        }

        private OrderedMap<string, Func<Rng, string, BodyInputs>> RankMakes()
        {
            CastMakers c = _cast;
            var m = new OrderedMap<string, Func<Rng, string, BodyInputs>>();
            // :729 mingRank(rank, people, design = null): `(random, style) => mingSoldier(random, style, rank, { people, design })`.
            Func<Rng, string, BodyInputs> MingRank(string rank, string people, double? design = null) => (random, style) => c.MingSoldier(random, style, rank, people, design);
            // :731 bannerRank(rank, mounted = false): `(random, style) => bannerman(random, style, rank, { mounted })`.
            Func<Rng, string, BodyInputs> BannerRank(string rank, bool mounted = false) => (random, style) => c.Bannerman(random, style, rank, mounted: mounted);
            // :735 sengokuArmy(side)'s ranks.
            void SengokuArmy(string army, DataNode side)
            {
                m[army + ".samurai"] = (random, style) => c.SengokuWarrior(random, side, style, "samurai");
                m[army + ".ashigaru"] = (random, style) => c.SengokuWarrior(random, side, style, "ashigaru");
                m[army + ".horse"] = (random, style) => c.SamuraiHorseman(random, side, style);
            }
            // :1852 steppeHorse(label)'s ranks.
            void SteppeHorse(string army)
            {
                m[army + ".rider"] = (random, style) => c.SteppeWarrior(random, style, "light", mounted: true);
                m[army + ".armoured"] = (random, style) => c.SteppeWarrior(random, style, style == "kheshigBow" || style == "saberShield" ? "medium" : "heavy", mounted: true);
            }
            // :1860 ming1449Rank(rank): `(random, style) => mingSoldier(random, style, rank, { people: 'ming' })`.
            Func<Rng, string, BodyInputs> Ming1449Rank(string rank) => (random, style) => c.MingSoldier(random, style, rank, "ming");
            DataNode mingPeople = _d["MING_PEOPLE"];
            string People(string key) => mingPeople[key].Text();

            // :748-935
            m["legion.legionary"] = (random, style) => c.DrilledSoldier(Preset("legionary"), random);
            m["legion.centurion"] = (random, style) => c.DrilledSoldier(Preset("centurion"), random);
            m["legion.ala"] = (random, style) => c.RomanHorseman(random, style);
            m["han.crossbow"] = (random, style) => c.DrilledSoldier(Preset("hanCrossbow"), random);
            m["han.shield"] = (random, style) => c.HanShieldman(random);
            m["han.horse"] = (random, style) => c.HanHorseman(random, style);
            m["han.lancer"] = (random, style) => c.HanHorseman(random, "hanLance");
            m["lords.knight"] = (random, style) => c.MountedKnight(random, style, "1381");
            // (also the guard of every English general of the Hundred Years' War, and he is a knight in plate as before: the white harness, of his general's own time)
            m["lords.knightFoot"] = (random, style) => c.NobleKnight(random, style, "1415");
            m["lords.foot"] = (random, style) => c.FootSoldier(random, style);
            // :777 `normaliseInputs({ ...rebel(random), style })`
            m["commons.rebel"] = (random, style) => c.Normalise(c.With(c.Rebel(random), ("style", style)));
            SengokuArmy("east", _d["SEKIGAHARA_EAST"]);
            SengokuArmy("west", _d["SEKIGAHARA_WEST"]);
            m["ming.elite"] = MingRank("elite", People("pyongyang"));
            m["ming.brigandine"] = MingRank("brigandine", People("pyongyang"));
            m["ming.garrison"] = MingRank("garrison", People("pyongyang"));
            m["ming.eliteInfantry"] = MingRank("eliteInfantry", "qi", 0);
            m["ming.horse"] = (random, style) => c.MingHorseman(random, style);
            m["banners.banner"] = BannerRank("banner");
            m["banners.bayara"] = BannerRank("bayara", true);
            m["banners.bayaraFoot"] = BannerRank("bayara");
            m["spanish.hidalgo"] = (random, style) => c.EuropeanSoldier(random, "hidalgo");
            m["spanish.rodelero"] = (random, style) => c.EuropeanSoldier(random, "rodelero");
            m["spanish.arquebusier"] = (random, style) => c.EuropeanSoldier(random, "arquebusier");
            m["spanish.horse"] = (random, style) => c.ConquistadorHorseman(random, style);
            m["inca.lord"] = (random, style) => c.IncaMan(random, style, "noble");
            m["inca.commoner"] = (random, style) => c.IncaMan(random, style, "commoner");
            m["dutch.musketeer"] = (random, style) => c.EuropeanSoldier(random, "musketeer");
            m["dutch.pikeman"] = (random, style) => c.EuropeanSoldier(random, style == "halberd" ? "halberdier" : "pikeman");
            m["dutch.officer"] = (random, style) => c.EuropeanSoldier(random, "officer");
            m["koxinga.ironMan"] = MingRank("ironMan", People("koxinga"));
            m["koxinga.brigandine"] = MingRank("brigandine", People("koxinga"));
            m["koxinga.lamellar"] = MingRank("brigandine", People("koxinga"), 3);
            m["koxinga.garrison"] = MingRank("garrison", People("koxinga"));
            m["koxinga.ronin"] = (random, style) => c.RoninWarrior(random, style);
            m["hospitallers.knight"] = (random, style) => c.Hospitaller(random, style, "knight");
            m["hospitallers.sergeant"] = (random, style) => c.Hospitaller(random, style, "sergeant");
            m["ottomans.heavy"] = (random, style) => c.OttomanSoldier(random, style, "heavy");
            m["ottomans.janissary"] = (random, style) => c.OttomanSoldier(random, style, "janissary");
            m["ottomans.azap"] = (random, style) => c.OttomanSoldier(random, style, "azap");
            m["raiders.ronin"] = (random, style) => c.RoninWarrior(random, style);
            m["raiders.samurai"] = (random, style) => c.WokouSamurai(random, style);
            m["raiders.japanese"] = (random, style) => c.WokouRaider(random, style, "japanese");
            m["raiders.chinese"] = (random, style) => c.WokouRaider(random, style, "chinese");
            m["coast.garrison"] = MingRank("garrison", People("coast"), _d["WOKOU"]["design"]["garrison"].Number());
            m["coast.brigandine"] = MingRank("brigandine", People("coast"), _d["WOKOU"]["design"]["brigandine"].Number());
            m["qi.eliteInfantry"] = MingRank("eliteInfantry", People("qi"), _d["QI"]["design"]["eliteInfantry"].Number());
            m["qi.elite"] = MingRank("elite", People("qi"), _d["QI"]["design"]["elite"].Number());
            m["swat.officer"] = (random, style) => c.SwatOfficer(random, style);
            m["infantry.rifleman"] = (random, style) => c.InfantrySoldier(random);
            m["yakuza.soldier"] = (random, style) => c.Yakuza(random, style);
            m["xiongnu.rider"] = (random, style) => c.XiongnuRider(random, style);
            m["crassus.legionary"] = (random, style) => c.RepublicanLegionary(random);
            m["crassus.gauls"] = (random, style) => c.GallicHorseman(random, style);
            m["parthians.archer"] = (random, style) => c.ParthianRider(random, style, "archer");
            m["parthians.cataphract"] = (random, style) => c.ParthianRider(random, style, "cataphract");
            m["lateRome.soldier"] = (random, style) => c.LateRomanSoldier(random, style);
            m["visigoths.warrior"] = (random, style) => c.GothWarrior(random, style);
            m["visigoths.noble"] = (random, style) => c.GothWarrior(random, style, "noble");
            m["visigoths.horse"] = (random, style) => c.GothWarrior(random, style, "noble", mounted: true);
            m["huns.rider"] = (random, style) => c.HunRider(random, style);
            m["huns.noble"] = (random, style) => c.HunRider(random, style, "noble");
            m["germans.warrior"] = (random, style) => c.GothWarrior(random, style);
            // :1507
            SengokuArmy("oda", _d["NAGASHINO_ODA"]);
            SengokuArmy("takeda", _d["NAGASHINO_TAKEDA"]);
            m["ako.ronin"] = (random, style) => c.EdoSamurai(random, style, "ako");
            m["kira.retainer"] = (random, style) => c.EdoSamurai(random, style, "retainer");
            m["satsuma.samurai"] = (random, style) => c.EdoSamurai(random, style, "satsuma");
            m["imperial1877.conscript"] = (random, style) => c.ImperialSoldier(random, style);
            // :1647
            m["british1841.line"] = (random, style) => c.BritishSoldier(random, style, "line");
            m["british1841.sepoy"] = (random, style) => c.BritishSoldier(random, style, "sepoy");
            m["qing1841.greenStandard"] = (random, style) => c.QingMan(random, style, "greenStandard");
            m["qing1841.villager"] = (random, style) => c.QingMan(random, style, "villager");
            m["qing1841.brave"] = (random, style) => c.QingMan(random, style, "brave");
            // :1861
            SteppeHorse("mongols");
            SteppeHorse("oirats");
            m["hungary1241.knight"] = (random, style) => c.Hungarian(random, style, "knight", mounted: true);
            m["hungary1241.knightFoot"] = (random, style) => c.Hungarian(random, style, "knight");
            m["hungary1241.foot"] = (random, style) => c.Hungarian(random, style, "foot");
            m["mamluks.trooper"] = (random, style) => c.Mamluk(random, style, "trooper", mounted: true);
            m["mamluks.emir"] = (random, style) => c.Mamluk(random, style, "emir", mounted: true);
            m["mamluks.auxiliary"] = (random, style) => c.SteppeWarrior(random, style, "light", mounted: true);
            m["ming1449.garrison"] = Ming1449Rank("garrison");
            m["ming1449.brigandine"] = Ming1449Rank("brigandine");
            m["ming1449.elite"] = Ming1449Rank("elite");
            m["ming1449.horse"] = (random, style) => c.MingHorseman(random, style);
            // :1894
            m["england.archer"] = (random, style) => c.EnglishArcher(random, style);
            m["england.manAtArms"] = (random, style) => c.EnglishManAtArms(random, style, "newer");
            m["france1415.knight"] = (random, style) => c.FrenchKnight(random, style, harness: "newer");
            m["france1415.bascinet"] = (random, style) => c.FrenchKnight(random, style, harness: "older", jupon: random.Next() < 0.5);
            m["france1415.horse"] = (random, style) => c.FrenchKnight(random, style, mounted: true, harness: "newer");
            m["france1415.retinue"] = (random, style) => c.FrenchFoot(random, style, "1415");
            m["gonzalo.arquebusier"] = (random, style) => c.EuropeanSoldier(random, "arquebusier");
            m["gonzalo.pike"] = (random, style) => c.Pikeman(random, "landsknecht", style);
            m["gonzalo.rodelero"] = (random, style) => c.EuropeanSoldier(random, "rodelero");
            m["france1503.gendarme"] = (random, style) => c.FrenchKnight(random, style, mounted: true);
            m["france1503.swiss"] = (random, style) => c.Pikeman(random, "swiss", style);
            m["france1503.crossbow"] = (random, style) => c.FrenchFoot(random, style, "1503");
            // :2072
            m["france1525.gendarme"] = (random, style) => c.FrenchKnight(random, style, mounted: true);
            m["france1525.swiss"] = (random, style) => c.FrenchPike(random, style, "swiss");
            m["france1525.blackBand"] = (random, style) => c.FrenchPike(random, style, "blackBand");
            m["imperial1525.pike"] = (random, style) => c.Landsknecht(random, style);
            m["imperial1525.doppelsoeldner"] = (random, style) => c.Landsknecht(random, style);
            m["imperial1525.arquebusier"] = (random, style) => c.EuropeanSoldier(random, "arquebusier");
            m["imperial1525.horse"] = (random, style) => c.ConquistadorHorseman(random, style);
            m["tlaxcala.warrior"] = (random, style) => c.OtumbaWarrior(random, style, "tlaxcalan");
            m["mexica.warrior"] = (random, style) => c.OtumbaWarrior(random, style, "warrior");
            m["mexica.elite"] = (random, style) => c.OtumbaWarrior(random, style, "elite");
            // :2280
            m["crusaders1187.brother"] = (random, style) => c.Crusader(random, style, "brother", mounted: true);
            m["crusaders1187.sergeant"] = (random, style) => c.Crusader(random, style, "sergeant");
            m["crusaders1187.foot"] = (random, style) => c.Crusader(random, style, "foot");
            m["ayyubids1187.light"] = (random, style) => c.AyyubidRider(random, style, "light");
            m["ayyubids1187.askari"] = (random, style) => c.AyyubidRider(random, style, "askari");
            // :2277 withoutLead({ leads, ...man }) => man
            m["ayyubids1187.sultan"] = (random, style) => WithoutLead(c.SaladinAtHattin());
            m["bretons1351.manAtArms"] = (random, style) => c.ThirtyMan(random, style, "breton");
            m["bemborough1351.manAtArms"] = (random, style) => c.ThirtyMan(random, style, "english");
            m["malta1565.knight"] = (random, style) => c.Hospitaller(random, style, "knight");
            m["malta1565.sergeant"] = (random, style) => c.Hospitaller(random, style, "sergeant");
            m["malta1565.spanish"] = (random, style) => c.EuropeanSoldier(random, style == "matchlock" ? "arquebusier" : "rodelero");
            m["malta1565.maltese"] = (random, style) => c.MalteseMan(random, style);
            // :2800
            m["optimal.alpha"] = (random, style) => c.OrderMan(random, "alpha", style);
            m["optimal.beta"] = (random, style) => c.OrderMan(random, "beta", style);
            m["optimal.gamma"] = (random, style) => c.OrderMan(random, "gamma", style);
            m["optimal.pike"] = (random, style) => c.OrderMan(random, "pike", style);
            m["optimal.shot"] = (random, style) => c.OrderMan(random, "shot", style);
            m["optimal.epsilon"] = (random, style) => c.OrderMan(random, "epsilon", style);
            m["optimal.lancer"] = (random, style) => c.OrderMan(random, "lancer", style);
            return m;
        }

        /// <summary>scenarios.js:2277 withoutLead({ leads, ...man }): the man without his `leads` key (a rest object: his unit mean carried).</summary>
        private BodyInputs WithoutLead(BodyInputs man)
        {
            BodyInputs rest = _cast.With(man);
            rest.JsDelete("leads");
            return rest;
        }
    }
}
