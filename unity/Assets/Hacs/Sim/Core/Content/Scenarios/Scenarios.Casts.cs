// src/scenarios.js (slice B6a): the levels' code, each level's `cast` (and its wings' `cast`) line for line, every draw in the source's
// order. A level not registered here throws NotPortedException where battleOf reaches its code (Scenarios.cs LevelCast).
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
        private BodyInputs Preset(string key) => _t.Body.Presets[key];

        private readonly RosterTables _unitNames = RosterTables.Load(null);

        /// <summary>
        /// `PRESETS[key].name` as the game reads it once roster.js has loaded: roster.js:172 unitNamed renames the PRESETS entry a warrior was made from
        /// (`base.name = unit`) when he wears its name, so PRESETS.centurion is named 'Centurion' and PRESETS.hanCrossbow 'Han Crossbowman' (not body.js's
        /// 'Marcus Caelius', 'Li Ling'). The Tables' PRESETS stay as body.js has them (Roster.cs head); the one place the content reads a preset's name
        /// (scenarios.js:34-35 legionSides) takes it here, for the keys whose roster entry keeps the preset's name (roster.js:215 hanCrossbow, :292 centurion).
        /// </summary>
        private string RosterName(string key)
        {
            string unit = _unitNames.UnitNames[key];
            return string.IsNullOrEmpty(unit) ? Preset(key).Name : unit;
        }

        private void Casts()
        {
            CastMakers c = _cast;
            DataNode legion = _d["LEGION"];
            DataNode legionHorse = _d["LEGION_HORSE"];

            // :2338 legion.cast, :33 legionSides(random)
            _levelCasts["legion"] = random => LegionSides(random, (int)legion["perSide"].Number());
            // :2344 legion.wings.cast
            _wingsCasts["legion"] = (random, sides) =>
            {
                int perSide = (int)legion["perSide"].Number();
                List<BodyInputs> red = Concat(Slice(sides["red"], 0, perSide - (int)Total(legionHorse["roman"])), Company(legionHorse["roman"], style => c.RomanHorseman(random, style)));
                List<BodyInputs> blue = Concat(Slice(sides["blue"], 0, perSide - (int)Total(legionHorse["han"])), Company(legionHorse["han"], style => c.HanHorseman(random, style)));
                return CastSides.Of(red, blue);
            };

            // :2462 rebellion.cast
            _levelCasts["rebellion"] = random =>
            {
                var red = new List<BodyInputs> { c.NobleKnight(random, "longsword", "1381"), c.FootSoldier(random, "spear"), c.FootSoldier(random, "bow"), c.FootSoldier(random, "longsword") };
                var blue = new List<BodyInputs>();
                for (int i = 0; i < 20; i++) blue.Add(c.Rebel(random));
                return CastSides.Of(red, blue);
            };
            // :2471 rebellion.wings.cast
            _wingsCasts["rebellion"] = (random, sides) =>
            {
                var red = new List<BodyInputs>();
                List<BodyInputs> given = sides["red"];
                for (int i = 0; i < given.Count; i++) red.Add(given[i].Outfit.Kind == "knight" ? c.With(given[i], ("mounted", true)) : given[i]);
                return CastSides.Of(red, sides["blue"]);
            };

            // :2494 sekigahara.cast
            _levelCasts["sekigahara"] = random => SekigaharaLed(SekigaharaSide(random, "east", _d["SEKIGAHARA_EAST"]), SekigaharaSide(random, "west", _d["SEKIGAHARA_WEST"]));
            // :2500 sekigahara.wings.cast
            _wingsCasts["sekigahara"] = (random, sides) =>
            {
                List<BodyInputs> red = Concat(sides["red"], Company(_d["SEKIGAHARA_HORSE"], style => c.SamuraiHorseman(random, _d["SEKIGAHARA_EAST"], style)));
                List<BodyInputs> blue = Concat(sides["blue"], Company(_d["SEKIGAHARA_HORSE"], style => c.SamuraiHorseman(random, _d["SEKIGAHARA_WEST"], style)));
                return CastSides.Of(red, blue);
            };

            // :1315 nagashino.cast (NAGASHINO_LEVEL)
            DataNode nagashino = _d["NAGASHINO"];
            _levelCasts["nagashino"] = random =>
            {
                var odaMen = new List<BodyInputs>();
                foreach (KeyValuePair<string, DataNode> rank in nagashino["oda"].Members) odaMen.AddRange(Company(rank.Value, style => c.SengokuWarrior(random, _d["NAGASHINO_ODA"], style, rank.Key))); // js-for-of (Object.entries(...).flatMap)
                List<BodyInputs> oda = ShootersBehind(odaMen);
                var takedaMen = new List<BodyInputs>();
                foreach (KeyValuePair<string, DataNode> rank in nagashino["takeda"].Members) takedaMen.AddRange(Company(rank.Value, style => c.SengokuWarrior(random, _d["NAGASHINO_TAKEDA"], style, rank.Key))); // js-for-of (Object.entries(...).flatMap)
                List<BodyInputs> takeda = ShootersBehind(takedaMen);
                List<BodyInputs> horse = Company(nagashino["takedaHorse"], style => c.SamuraiHorseman(random, _d["NAGASHINO_TAKEDA"], style));
                // Led by Nobunaga (forty-one that summer) and Katsuyori (twenty-nine), each among his samurai.
                int nobunaga = -1;
                for (int i = 0; i < oda.Count && nobunaga < 0; i++) if (oda[i].Outfit?.Kind != "ashigaru") nobunaga = i;
                if (nobunaga < 0) throw new NotPortedException("scenarios.js:1320 nagashino: `oda[-1]` (no samurai among the Oda): the source writes key -1 of an array");
                oda[nobunaga] = c.With(oda[nobunaga], ("name", "Oda Nobunaga"), ("age", 41.0), ("leads", true));
                takeda[0] = c.With(takeda[0], ("name", "Takeda Katsuyori"), ("age", 29.0), ("leads", true));
                return CastSides.Of(Concat(takeda, horse), oda);
            };

            // :2525 pyongyang.cast, :145 pyongyangSides(random)
            _levelCasts["pyongyang"] = PyongyangSides;
            // :2537 pyongyang.wings.cast: Li Rusong's horse with the Ming, the few mounted samurai with the Japanese.
            _wingsCasts["pyongyang"] = (random, sides) => CastSides.Of(
                Concat(sides["red"], Company(_d["PYONGYANG_HORSE"], style => c.MingHorseman(random, style))),
                Concat(sides["blue"], Company(_d["PYONGYANG_JAPANESE_HORSE"], style => c.SamuraiHorseman(random, _d["SEKIGAHARA_WEST"], style))));

            // :1493 shiroyama.cast (SHIROYAMA_LEVEL)
            DataNode shiroyama = _d["SHIROYAMA"];
            _levelCasts["shiroyama"] = random =>
            {
                List<BodyInputs> red = Company(shiroyama["satsuma"], style => c.EdoSamurai(random, style, "satsuma"));
                red[0] = c.With(red[0], ("name", "Saigō Takamori"), ("age", 49.0), ("leads", true));
                List<BodyInputs> blue = Company(shiroyama["imperial"], style => c.ImperialSoldier(random, style));
                int middle = (int)Math.Floor(blue.Count / 2.0);
                blue[middle] = c.With(blue[middle], ("name", "Yamagata Aritomo"), ("age", 39.0), ("leads", true));
                return CastSides.Of(red, blue);
            };

            // :2368 mobei.cast
            DataNode mobei = _d["MOBEI"];
            _levelCasts["mobei"] = random =>
            {
                var shields = new List<BodyInputs>();
                for (int i = 0; i < mobei["shield"].Number(); i++) shields.Add(c.HanShieldman(random));
                int crossbow = (int)mobei["crossbow"].Number();
                int named = (int)Math.Floor(crossbow / 2.0);
                var crossbowmen = new List<BodyInputs>();
                for (int index = 0; index < crossbow; index++) crossbowmen.Add(c.DrilledSoldier(Preset("hanCrossbow"), random, index == named ? "Wei Qing" : null));
                // (Each named commander leads his side, `leads`: its general, wherever he stands in its order; sidegeneral.js.)
                CastMakers.Assign(crossbowmen[named], "leads", true);
                var lancers = new List<BodyInputs>();
                for (int i = 0; i < mobei["lancer"].Number(); i++) lancers.Add(c.HanHorseman(random, "hanLance"));
                List<BodyInputs> xiongnu = Company(mobei["xiongnu"], style => c.XiongnuRider(random, style));
                xiongnu[0] = c.With(xiongnu[0], ("name", "Yizhixie"), ("leads", true));
                List<BodyInputs> red = Concat(Concat(Concat(shields, crossbowmen), lancers), Company(mobei["horse"], style => c.HanHorseman(random, style)));
                return CastSides.Of(red, xiongnu);
            };

            // :2395 carrhae.cast
            DataNode carrhae = _d["CARRHAE"];
            _levelCasts["carrhae"] = random =>
            {
                List<BodyInputs> parthians = Concat(Company(carrhae["parthians"]["archer"], style => c.ParthianRider(random, style, "archer")), Company(carrhae["parthians"]["cataphract"], style => c.ParthianRider(random, style, "cataphract")));
                int surena = (int)carrhae["parthians"]["archer"]["steppeBow"].Number();
                parthians[surena] = c.With(parthians[surena], ("name", "Surena"), ("leads", true));
                var legion = new List<BodyInputs>();
                for (int index = 0; index < carrhae["legionaries"].Number(); index++) legion.Add(c.RepublicanLegionary(random, index == 0 ? "Marcus Licinius Crassus" : null));
                CastMakers.Assign(legion[0], "leads", true);
                List<BodyInputs> gauls = Company(carrhae["gauls"], style => c.GallicHorseman(random, style));
                gauls[0] = c.With(gauls[0], ("name", "Publius Licinius Crassus"));
                return CastSides.Of(Concat(legion, gauls), parthians);
            };

            // :2430 catalaunian.cast
            DataNode cat = _d["CATALAUNIAN"];
            _levelCasts["catalaunian"] = random =>
            {
                List<BodyInputs> romans = Company(cat["romans"], style => c.LateRomanSoldier(random, style));
                romans[0] = c.With(romans[0], ("name", "Flavius Aetius"), ("leads", true));
                List<BodyInputs> horse = Company(cat["visigothHorse"], style => c.GothWarrior(random, style, "noble", true));
                horse[0] = c.With(horse[0], ("name", "Theoderic"));
                horse[1] = c.With(horse[1], ("name", "Thorismund"));
                List<BodyInputs> nobles = Company(cat["huns"]["noble"], style => c.HunRider(random, style, "noble"));
                nobles[0] = c.With(nobles[0], ("name", "Attila"), ("leads", true));
                List<BodyInputs> red = Concat(Concat(Concat(romans, Company(cat["archers"], style => c.LateRomanSoldier(random, style))), Company(cat["visigoths"], style => c.GothWarrior(random, style))), horse);
                List<BodyInputs> blue = Concat(Concat(nobles, Company(cat["huns"]["rider"], style => c.HunRider(random, style))), Company(cat["germans"], style => c.GothWarrior(random, style)));
                return CastSides.Of(red, blue);
            };

            // :1609 canton.cast (CANTON_LEVEL)
            DataNode canton = _d["CANTON"];
            _levelCasts["canton"] = random =>
            {
                List<BodyInputs> red = GoughsMen(random, canton["british"]);
                var qing = new List<BodyInputs>();
                foreach (KeyValuePair<string, DataNode> rank in canton["qing"].Members) qing.AddRange(Company(rank.Value, style => c.QingMan(random, style, rank.Key))); // js-for-of (Object.entries(...).flatMap)
                Led(red, 0, "Sir Hugh Gough", 61);
                red[0] = RedcoatOfficer(red[0], 6);
                // (Which officer held the heights that day we could not find: a title.)
                return CastSides.Of(red, WithGeneral(qing, c.With(c.QingGeneral(random), ("name", "Banner commander"))));
            };

            // :1636 sanyuanli.cast (SANYUANLI_LEVEL)
            DataNode sanyuanli = _d["SANYUANLI"];
            _levelCasts["sanyuanli"] = random =>
            {
                List<BodyInputs> red = GoughsMen(random, sanyuanli["british"]);
                Led(red, red.Count - 1, "Lieutenant Hadfield"); // (who commanded the company cut off in the rain; one of the two redcoats)
                red[red.Count - 1] = RedcoatOfficer(red[red.Count - 1], 7);
                List<BodyInputs> villagers = Company(sanyuanli["villagers"], style => c.QingMan(random, style, "villager"));
                // :1578 sanyuanliLeader(random)
                BodyInputs leader = c.With(c.QingMan(random, "dao", "villager"), ("name", "He Yucheng"), ("age", 40.0), ("leads", true), ("charging", 2.5));
                return CastSides.Of(red, WithGeneral(villagers, leader));
            };

            // :2196 thirty.cast (THIRTY_LEVEL)
            DataNode thirty = _d["THIRTY"];
            _levelCasts["thirty"] = random =>
            {
                List<BodyInputs> Side(string people, string captain)
                {
                    List<BodyInputs> men = Company(people == "breton" ? thirty["bretons"] : thirty["english"], style => c.ThirtyMan(random, style, people));
                    men[0] = c.With(men[0], ("name", captain), ("leads", true));
                    return men;
                }
                List<BodyInputs> red = Side("breton", "Jean de Beaumanoir");
                return CastSides.Of(red, Side("english", "Robert Bemborough"));
            };

            // :2152 hattin.cast (HATTIN_LEVEL)
            DataNode hattin = _d["HATTIN"];
            _levelCasts["hattin"] = random =>
            {
                BodyInputs ridefort = c.With(c.Crusader(random, "templar", "brother", true), ("name", "Gérard de Ridefort"), ("leads", true));
                List<BodyInputs> knights = Company(hattin["franks"]["brother"], style => c.Crusader(random, style, "brother", true));
                List<BodyInputs> foot = Company(hattin["franks"]["foot"], style => c.Crusader(random, style, "foot"));
                List<BodyInputs> riders = Concat(Company(hattin["ayyubids"]["light"], style => c.AyyubidRider(random, style, "light")), Company(hattin["ayyubids"]["askari"], style => c.AyyubidRider(random, style, "askari")));
                var red = new List<BodyInputs>(foot) { ridefort };
                red.AddRange(knights);
                var blue = new List<BodyInputs> { c.SaladinAtHattin() };
                blue.AddRange(riders);
                return CastSides.Of(red, blue);
            };

            // :2692 port.cast
            _levelCasts["port"] = random => CastSides.Of(
                new List<BodyInputs> { c.SwatOfficer(random, "handgun"), c.SwatOfficer(random, "baton"), c.SwatOfficer(random, "baton"), c.SwatOfficer(random, "handgun") },
                new List<BodyInputs> { c.Yakuza(random, "knife"), c.Yakuza(random, "katana"), c.Yakuza(random, "knife"), c.Yakuza(random, "handgun"), c.Yakuza(random, "knife"), c.Yakuza(random, "knife") });

            // B6b: the seventeen levels B6a left (Scenarios.Casts.More.cs).
            CastsMore();
        }

        /// <summary>
        /// scenarios.js:93 sekigaharaSide(random, army, colours): each rank's warriors of SEKIGAHARA_SIDE[army], style by style, in its order;
        /// then the shooters behind the rest (`sort` by STYLES' `ranged`: JS's sort is stable).
        /// </summary>
        private List<BodyInputs> SekigaharaSide(Rng random, string army, DataNode colours)
        {
            var warriors = new List<BodyInputs>();
            foreach (KeyValuePair<string, DataNode> rank in _d["SEKIGAHARA_SIDE"][army].Members) // js-for-of (Object.entries)
                foreach (KeyValuePair<string, DataNode> style in rank.Value.Members) // js-for-of (Object.entries)
                    for (int index = 0; index < style.Value.Number(); index += 1) warriors.Add(_cast.SengokuWarrior(random, colours, style.Key, rank.Key));
            Js.StableSort(warriors, (a, b) => Shooter(a) - Shooter(b));
            return warriors;
        }

        /// <summary>scenarios.js:140 shootersBehind(warriors): the shooters behind the rest, in place (JS's sort is stable).</summary>
        private List<BodyInputs> ShootersBehind(List<BodyInputs> warriors)
        {
            Js.StableSort(warriors, (a, b) => Shooter(a) - Shooter(b));
            return warriors;
        }

        /// <summary>
        /// scenarios.js:145 pyongyangSides(random): PYONGYANG_MING's ranks, style by style, each man made by mingSoldier with his rank's
        /// PYONGYANG_MING_RANK (`{ people, design }`, or none: 'ming', null); PYONGYANG_JAPANESE's by sengokuWarrior in SEKIGAHARA_WEST's
        /// colours; each side's shooters behind, its first man its commander.
        /// </summary>
        private CastSides PyongyangSides(Rng random)
        {
            DataNode mingRanks = _d["PYONGYANG_MING_RANK"];
            var ming = new List<BodyInputs>();
            foreach (KeyValuePair<string, DataNode> rank in _d["PYONGYANG_MING"].Members) // js-for-of (Object.entries)
            {
                DataNode options = mingRanks.Has(rank.Key) ? mingRanks[rank.Key] : null;
                string people = options != null && options.Has("people") ? options["people"].Text() : "ming";
                double? design = options != null && options.Has("design") && !options["design"].IsNull ? options["design"].Number() : (double?)null;
                foreach (KeyValuePair<string, DataNode> style in rank.Value.Members) // js-for-of (Object.entries)
                    for (int index = 0; index < style.Value.Number(); index += 1) ming.Add(_cast.MingSoldier(random, style.Key, rank.Key, people, design));
            }
            var japanese = new List<BodyInputs>();
            foreach (KeyValuePair<string, DataNode> rank in _d["PYONGYANG_JAPANESE"].Members) // js-for-of (Object.entries)
                foreach (KeyValuePair<string, DataNode> style in rank.Value.Members) // js-for-of (Object.entries)
                    for (int index = 0; index < style.Value.Number(); index += 1) japanese.Add(_cast.SengokuWarrior(random, _d["SEKIGAHARA_WEST"], style.Key, rank.Key));
            List<BodyInputs> red = ShootersBehind(ming);
            List<BodyInputs> blue = ShootersBehind(japanese);
            // Led by the two commanders: Li Rusong for the Ming, Konishi Yukinaga in the city.
            red[0] = _cast.With(_cast.MingCommander(red[0]), ("name", "Li Rusong"), ("leads", true));
            blue[0] = _cast.With(blue[0], ("name", "Konishi Yukinaga"), ("leads", true));
            return CastSides.Of(red, blue);
        }

        /// <summary>scenarios.js:100 `shooter`: 1 for a man whose style shoots (STYLES[style].ranged), else 0.</summary>
        private double Shooter(BodyInputs warrior) => warrior.Style != null && _t.Moves.Styles.TryGetValue(warrior.Style, out StyleSpec spec) && spec.Ranged != null ? 1 : 0;

        /// <summary>scenarios.js:1582 goughsMen(random, ranks): each rank's men, in the ranks' order.</summary>
        private List<BodyInputs> GoughsMen(Rng random, DataNode ranks)
        {
            var men = new List<BodyInputs>();
            foreach (KeyValuePair<string, DataNode> rank in ranks.Members) men.AddRange(Company(rank.Value, style => _cast.BritishSoldier(random, style, rank.Key))); // js-for-of
            return men;
        }

        /// <summary>scenarios.js:1572 withGeneral(men, general): the general put in the middle of the men who close (`slice` as JS's, -1 too).</summary>
        private List<BodyInputs> WithGeneral(List<BodyInputs> men, BodyInputs general)
        {
            var fighting = new List<BodyInputs>();
            for (int i = 0; i < men.Count; i++) if (!(men[i].Style != null && _t.Moves.Styles.TryGetValue(men[i].Style, out StyleSpec spec) && spec.Ranged != null)) fighting.Add(men[i]);
            int at = fighting.Count == 0 ? -1 : men.IndexOf(fighting[(int)Math.Floor(fighting.Count / 2.0)]);
            int cut = at >= 0 ? at : men.Count + at < 0 ? 0 : men.Count + at;
            var placed = Slice(men, 0, cut);
            placed.Add(general);
            placed.AddRange(Slice(men, cut, men.Count));
            return placed;
        }

        /// <summary>scenarios.js:33 legionSides(random, count): the two armies of Rome against Han, `count` a side.</summary>
        private CastSides LegionSides(Rng random, int count)
        {
            DataNode legion = _d["LEGION"];
            double century = legion["century"].Number();
            var red = new List<BodyInputs>(count);
            for (int index = 0; index < count; index++)
                red.Add(_cast.DrilledSoldier(index % century == 0 ? Preset("centurion") : Preset("legionary"), random, index == 0 ? RosterName("centurion") : null));
            var blue = new List<BodyInputs>(count);
            int named = (int)Math.Floor(legion["ranks"]["perRow"].Number() / 2);
            for (int index = 0; index < count; index++)
                blue.Add(_cast.DrilledSoldier(Preset("hanCrossbow"), random, index == named ? RosterName("hanCrossbow") : null));
            return CastSides.Of(red, blue);
        }
    }
}
