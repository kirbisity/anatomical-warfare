// src/custombattle.js (slice B6d), line for line: the player's own battle in Battle Mode. A battle is plain data (LevelPlain, as the source's: kept
// in the page's storage as JSON), settled into its bounds (settleBattle), made a level (customLevel) that muster.js musterLevel sets up; a side
// made afresh is a random army (freshSide: randomarmy.js) costing what the player's costs (matchEnemy, rollSide, changeBattle, firstBattle).
// CUSTOM_BATTLE is CustomBattleTables' (gen-setups.mjs). A man loaded from a saved setup holds his inputs: a plain object read from JSON, or (made
// in C#) the BodyInputs themselves (LevelPlain.OfInputs), as the source's object.
// The grounds `pyongyang` and `canaltown` (CUSTOM_BATTLE.maps' getters over places/pyongyang.js and places/canaltown.js) are made here on
// first use. Not reachable yet, thrown where reached (NotPortedException): drawUp's 'level' order (muster.js: physics.js spacedRoom, B3-S). i18n/words.js tname
// is the module's own at its default language, 'en' (the English name: the page's language is not the simulation's).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>The page's storage, as readCustomBattle and writeCustomBattle are handed it (custombattleview.js: localStorage).</summary>
    public interface ICustomStorage
    {
        string GetItem(string key);
        void SetItem(string key, string value);
    }

    /// <summary>customFactions' entry: `{ key, label, glyph, region }`.</summary>
    public sealed class CustomFaction
    {
        public string Key, Label, Glyph, Region;
    }

    /// <summary>customLevel(battle): the level (as battleOf's: its plain keys, its units, its cast) and its men's places as put.</summary>
    public sealed class CustomLevel
    {
        public ScenarioLevel Level;
        public OrderedMap<string, List<SetupUnit>> Units => Level.Units;
        /// <summary>`level.caps`: `{ side, total }`.</summary>
        public double SideCap, TotalCap;
        /// <summary>`level.cast()`: each side's men as the battle makes them (the source's takes no random; neither does this).</summary>
        public CastSides Cast() => Level.Cast(null);
        /// <summary>A side's men as the battle makes them, every edit and build laid on, before the side's colours (Unity's own: the setup's editor starts from them).</summary>
        public Func<string, List<BodyInputs>> Made;
    }

    public sealed class CustomBattles
    {
        private readonly string[] Corners = { "red", "blue" };
        /// <summary>i18n/words.js SEP.</summary>
        private const string Sep = " · ";

        private readonly Tables _t;
        private readonly FactionBook _factions;
        private readonly RosterCards _roster;
        private readonly Scenarios _scenarios;
        private readonly ArmyCost _cost;
        private readonly ArmyThemes _themes;
        private readonly Muster _muster;
        private readonly RandomArmy _armies;
        private readonly UnitEditor _editor;
        private readonly DataNode _c;
        private readonly List<string> _getters = new List<string>();
        private readonly MemoTables _memo = new MemoTables();

        public CustomBattles(Tables t, FactionBook factions, RosterCards roster, Scenarios scenarios, ArmyCost cost, ArmyThemes themes, Muster muster, RandomArmy armies, UnitEditor editor, CustomBattleTables tables)
        {
            _t = t;
            _factions = factions;
            _roster = roster;
            _scenarios = scenarios;
            _cost = cost;
            _themes = themes;
            _muster = muster;
            _armies = armies;
            _editor = editor;
            _c = tables.Tables["CUSTOM_BATTLE"];
            const string head = "CUSTOM_BATTLE.maps.";
            for (int i = 0; i < tables.Getters.Count; i++)
            {
                string path = tables.Getters[i].Text();
                if (!path.StartsWith(head, StringComparison.Ordinal)) throw new NotPortedException("custombattle.js " + path + ": a getter past the grounds");
                _getters.Add(path.Substring(head.Length));
            }
        }

        /// <summary>CUSTOM_BATTLE (:30).</summary>
        public DataNode C => _c;

        public string Key => _c["key"].Text();

        // ---- The grounds -------------------------------------------------------------------------------------------------------------------

        /// <summary>`Object.keys(CUSTOM_BATTLE.maps)`: the plain grounds in order, then the two made on first use (:76, :79, last in the object).</summary>
        public List<string> MapKeys()
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> map in _c["maps"].Members) keys.Add(map.Key); // js-for-of (Object.keys)
            keys.AddRange(_getters);
            keys.Add(TownInside);
            return keys;
        }

        /// <summary>`key in CUSTOM_BATTLE.maps`.</summary>
        public bool HasMap(string key) => key != null && (_c["maps"].Has(key) || _getters.Contains(key) || key == TownInside);

        /// <summary>The ground <paramref name="key"/> as the content has it (the made-in-code pyongyang too), null for none; throws NotPortedException for a ground not ported.</summary>
        public DataNode GroundOf(string key) => MapNamed(key);

        private DataNode MapNamed(string key)
        {
            if (key == null) return null;
            if (key == "subway") return _subwayMade ??= BattlePlatform();
            if (key == TownInside) return _townMade ??= InsidePyongyang();
            if (_c["maps"].Has(key)) return _c["maps"][key];
            if (!_getters.Contains(key)) return null;
            // :76 `get pyongyang() { return (customPyongyangMade ??= customPyongyang()); }`
            if (key == "pyongyang") return _pyongyangMade ??= CustomPyongyang();
            // :79 `get canaltown() { return (customCanalTownMade ??= customCanalTown()); }`
            if (key == "canaltown") return _canalTownMade ??= CustomCanalTown();
            throw new NotPortedException("custombattle.js CUSTOM_BATTLE.maps." + key + ": a getter ground this port does not make");
        }

        // ---- the subway's platform (Unity's own) -----------------------------------------------------------------------------------------

        private DataNode _subwayMade;

        /// <summary>Half the length of the platform a battle is fought on (m): a carriage and its couplings (props/subway.js SUBWAY_CAR: 18.35 m, 0.8 between two). The duel's floor there is 4.2.</summary>
        public const double SubwayBattleHalfX = 10;
        /// <summary>Half the width of it (m): from the columns before the edge to the tiled wall, of a platform 8.45 m wide (the viewer's PlaceDressing.PlatformWide).</summary>
        public const double SubwayBattleHalfZ = 3.5;

        /// <summary>
        /// The subway as a battle's ground: the page's own (SUBWAY_ARENA, the same edge as far past the floor and the same drop to the tracks) but a carriage long and as wide as the platform. The page
        /// gave a battle the two duellists' floor, a strip 8.4 by 2.7 m along the edge, and each side 0.6 by 1.5 m of it. The edge is at one side of the fight, not under it; there is nothing on the
        /// platform to stand round.
        /// </summary>
        private DataNode BattlePlatform()
        {
            DataNode page = _c["maps"]["subway"], drop = page["arena"]["drop"], camera = page["camera"];
            string N(DataNode n) => Js.NumberToString(n.Number());
            string json = "{\"label\":\"" + page["label"].Text() + "\",\"icon\":\"" + page["icon"].Text() + "\""
                + ",\"arena\":{\"halfX\":" + Js.NumberToString(SubwayBattleHalfX) + ",\"halfZ\":" + Js.NumberToString(SubwayBattleHalfZ)
                + ",\"drop\":{\"at\":" + Js.NumberToString(SubwayBattleHalfZ + (drop["at"].Number() - page["arena"]["halfZ"].Number())) + ",\"floor\":" + N(drop["floor"]) + ",\"to\":" + Js.NumberToString(SubwayBattleHalfZ + (drop["to"].Number() - page["arena"]["halfZ"].Number())) + ",\"reason\":\"" + drop["reason"].Text() + "\"}}"
                + ",\"camera\":{\"yaw\":" + N(camera["yaw"]) + ",\"pitch\":" + N(camera["pitch"]) + ",\"distance\":" + N(camera["distance"]) + ",\"maxDistance\":" + N(camera["maxDistance"]) + "}}";
            return Data.ParseJson(json, "the subway's platform as a battle's ground");
        }

        // ---- :187 customCanalTown ------------------------------------------------------------------------------------------------------

        private DataNode _canalTownMade;

        /// <summary>places/canaltown.js CANAL_TOWN.court: the battle's court on the quay square (story/battles/02-wokou.js: arena halfX 18, halfZ 9), kept clear and level by the place.</summary>
        public const double CanalTownCourtHalfX = 18, CanalTownCourtHalfZ = 9;

        /// <summary>
        /// :187 customCanalTown(): the Jiangnan canal town of the wokou chapter as a custom battle's ground: the square's court (CANAL_TOWN.court,
        /// level paving at the ground's own height, so the floor is the place's; no works), the battle's camera (02-wokou.js view.camera), and the
        /// place's own weathers (CANAL_TOWN_WEATHER: damp, rain, dry; the first the default).
        /// </summary>
        private static DataNode CustomCanalTown()
        {
            string Weather(string key, string label, string icon) => "{\"key\":\"" + key + "\",\"label\":\"" + label + "\",\"icon\":\"" + icon + "\"}";
            string json = "{\"label\":\"Jiangnan canal town\",\"icon\":\"pagoda\""
                + ",\"arena\":{\"halfX\":" + Js.NumberToString(CanalTownCourtHalfX) + ",\"halfZ\":" + Js.NumberToString(CanalTownCourtHalfZ) + "}"
                + ",\"camera\":{\"yaw\":-0.5,\"pitch\":0.42,\"distance\":22,\"maxDistance\":28}"
                + ",\"weathers\":[" + string.Join(",",
                    Weather("damp", "Mist after rain", "haze"),
                    Weather("rain", "Showers", "rain"),
                    Weather("dry", "Broken cloud, dry", "cloud")) + "]}";
            return Data.ParseJson(json, "custombattle.js:187 customCanalTown()");
        }

        // ---- :203 customPyongyang ------------------------------------------------------------------------------------------------------

        private DataNode _pyongyangMade;
        private Works _pyongyangWorks;
        private PyongyangTown _pyongyang;

        /// <summary>
        /// places/pyongyang.js as this object reads it (pyongyangPlan(): made once, as the module's `pyPlanMade`): its `outside` is the ground under
        /// the walls of Pyongyang (no export reaches the plan, so it is no table object: the world holds it by value).
        /// </summary>
        public PyongyangTown Pyongyang => _pyongyang ??= new PyongyangTown(PyongyangTables.Load());

        /// <summary>The works a ground made in code holds (customPyongyang's), null for a plain ground's.</summary>
        private Works WorksOf(DataNode map) => map != null && ReferenceEquals(map, _pyongyangMade) ? _pyongyangWorks : null;

        /// <summary>
        /// :203 customPyongyang(): the walls of Pyongyang as a custom battle's ground: the battle's own wall (story/battles/03-pyongyang.js
        /// PYONGYANG_1593.wall's foot and height, written here as the source writes them) at the floor's east end, without that day's ladders;
        /// the place's field under it; both sides' zones before it; the place's weathers. Its plain keys as a DataNode, its works (story/ground
        /// walls.js wallWorks, spread with the ground and `placeDraws`) the object itself, held beside it (WorksOf).
        /// </summary>
        private DataNode CustomPyongyang()
        {
            const double wallX = 1, wallHeight = 4.5;
            const double halfZ = 9;
            StoryWallWorks wall = StoryWalls.WallWorks(wallX, new[] { -halfZ - 0.5, halfZ + 0.5 }, wallHeight);
            // `{ ...works, ground: [pyongyangPlan().outside], placeDraws: true }`
            _pyongyangWorks = new Works { Ditches = wall.Works.Ditches, Walls = wall.Works.Walls, Ladders = wall.Works.Ladders, Ground = new List<Ground> { Pyongyang.Outside() }, PlaceDraws = true };
            // (Red's ground from 70 m out to 36, blue's from 30 to 7 m short of the wall's foot: the 6 m between them the two lines' no man's land.)
            string Zone(double from, double to) => "{\"x\":[" + Js.NumberToString(wallX - from) + "," + Js.NumberToString(wallX - to) + "],\"z\":[" + Js.NumberToString(-halfZ + 1) + "," + Js.NumberToString(halfZ - 1) + "]}";
            string json = "{\"label\":\"Walls of Pyongyang\",\"icon\":\"castle\""
                + ",\"arena\":{\"halfX\":70,\"halfZ\":" + Js.NumberToString(halfZ) + "}"
                + ",\"zones\":{\"red\":" + Zone(67, 37) + ",\"blue\":" + Zone(31, 7) + "}"
                + ",\"middle\":" + Js.NumberToString(wallX - 34)
                + ",\"camera\":{\"yaw\":-0.9,\"pitch\":0.38,\"distance\":22,\"maxDistance\":30}"
                + ",\"weathers\":" + PyongyangWeathers() + "}";
            return Data.ParseJson(json, "custombattle.js:203 customPyongyang()");
        }

        private static string PyongyangWeathers()
        {
            string Weather(string key, string label, string icon) => "{\"key\":\"" + key + "\",\"label\":\"" + label + "\",\"icon\":\"" + icon + "\"}";
            return "[" + string.Join(",",
                Weather("snow", "Snow showers, afternoon", "snowflake"),
                Weather("dawn", "Clear early morning, gate in shade", "sun"),
                Weather("morning", "Snow showers, mid-morning", "snowflake"),
                Weather("late", "Late afternoon, low sun", "sun"),
                Weather("overcast", "Overcast, light snow", "cloud"),
                Weather("heavysnow", "Heavy snow", "snowflake"),   // (Unity's own, 12-24)
                Weather("hazy", "Snow showers, hazier sky", "haze"),
                Weather("bare", "Clear, no snow lying", "sun")) + "]";
        }

        // ---- inside Pyongyang (Unity's own) --------------------------------------------------------------------------------------------

        /// <summary>The ground inside the walls: the broad street where the set battle of Pyongyang is fought, by the name the picture has for it.</summary>
        public const string TownInside = "pyongyangtown";
        private DataNode _townMade;

        /// <summary>
        /// Inside the walls of Pyongyang as a custom battle's ground: the set battle's own street with its yard walls, houses and yards solid (scenarios.js:2521 SCENARIOS.pyongyang, its wings' floor
        /// and zones), and the walls' own weathers. Its floor's solids are given it where its floor is made (<see cref="StreetOf"/>).
        /// </summary>
        private static DataNode InsidePyongyang() => Data.ParseJson("{\"label\":\"Inside Pyongyang\",\"icon\":\"pagoda\",\"arena\":{\"halfX\":26,\"halfZ\":15}"
            + ",\"zones\":{\"red\":{\"x\":[-25.4,-3],\"z\":[-9.2,9.2]},\"blue\":{\"x\":[3,25.4],\"z\":[-9.2,9.2]}}"
            + ",\"camera\":{\"yaw\":-0.5,\"pitch\":0.42,\"distance\":18,\"maxDistance\":26},\"weathers\":" + PyongyangWeathers() + "}", "the street inside Pyongyang");

        /// <summary>The solids of a floor fought on in <paramref name="scene"/>: the street inside Pyongyang's (the set battle's one object); null for any other.</summary>
        public Hacs.Sim.Physics.TerrainData StreetOf(string scene) => scene != TownInside ? null
            : PlacesPack.FloorOf(_t, "pyongyang") ?? throw new NotPortedException("inside Pyongyang: the Tables hold no places");

        /// <summary>
        /// The floor a duel is fought on at a place whose ground has works or solids of its own (the street inside Pyongyang; the walls of Pyongyang: the wall, and the field the snow is drawn on): the custom battle's there,
        /// its walls as solid, one object a place; and where along it the two sides meet (the ground's `middle`). Null: the place's plain floor (PlaceArenas).
        /// </summary>
        public Hacs.Sim.Engine.Arena DuelFloor(string place, out double middle)
        {
            middle = 0;
            DataNode map = MapNamed(place);
            if (place == TownInside)
            {
                if (!_duelFloors.TryGetValue(place, out Hacs.Sim.Engine.Arena street))
                {
                    _duelFloors[place] = street = LevelWorld.ArenaOf(LevelPlain.From(map["arena"]), place);
                    street.Terrain = StreetOf(place);
                    street.JsSet("terrain");
                }
                return street;
            }
            Works works = WorksOf(map);
            if (works == null) return null;
            if (map.Has("middle")) middle = map["middle"].Number();
            if (!_duelFloors.TryGetValue(place, out Hacs.Sim.Engine.Arena floor))
                _duelFloors[place] = floor = LevelWorld.ArenaOf(LevelPlain.From(map["arena"]).With(("works", LevelPlain.OfWorks(works))), place);
            return floor;
        }
        private readonly OrderedMap<string, Hacs.Sim.Engine.Arena> _duelFloors = new OrderedMap<string, Hacs.Sim.Engine.Arena>();

        /// <summary>:103 customWeathersOf(map): the ground's weathers (`{ key, label, icon }` each), or none.</summary>
        public List<DataNode> CustomWeathersOf(string map)
        {
            var list = new List<DataNode>();
            DataNode ground = MapNamed(map);
            if (ground == null) return list;
            if (!ground.Has("weathers"))
            {
                // (Unity's own, 12-25, the coordinator's word: weather a setting of every place. These grounds of the page's have none; here each has a dry day,
                // the first and so the default, which is the ground as it was, and a rain)
                if (Array.IndexOf(DryOrRain, map) >= 0) list.AddRange(_dryOrRain ??= MadeDryOrRain());
                return list;
            }
            for (int i = 0; i < ground["weathers"].Count; i++) list.Add(ground["weathers"][i]);
            return list;
        }

        /// <summary>The page's grounds Unity gives a dry day and a rain (the canal town and Pyongyang have their own weathers).</summary>
        public string[] DryOrRain { get; } = { "meadow", "agincourt", "coastFort", "pearlRiver" };
        /// <summary>The weather whose battle is fought under the simulation's rain rule (`rules.rain`: a matchlock misfires at its rainy rate), on every ground that has it.</summary>
        public const string RainKey = "rain";
        private List<DataNode> _dryOrRain;
        private static List<DataNode> MadeDryOrRain()
        {
            DataNode made = Data.ParseJson("[{\"key\":\"dry\",\"label\":\"Dry\",\"icon\":\"cloud\"},{\"key\":\"rain\",\"label\":\"Showers\",\"icon\":\"rain\"}]", "Unity's own: a dry day and a rain");
            var list = new List<DataNode>();
            for (int i = 0; i < made.Count; i++) list.Add(made[i]);
            return list;
        }

        /// <summary>:256 mapOf(battle): its map's ground, else the first's.</summary>
        private DataNode MapOf(LevelPlain battle) => MapNamed(PropertyKey(battle["map"])) ?? MapNamed(First["map"].Text());

        private DataNode First => _c["first"];

        // ---- The factions and their units --------------------------------------------------------------------------------------------------

        /// <summary>:106 customFactions(): the factions a side may be (those with fighters or a period army), in factions.js order.</summary>
        public List<CustomFaction> CustomFactions()
        {
            var list = new List<CustomFaction>();
            IReadOnlyList<string> keys = _factions.PolityKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                if (_roster.CardsOf(key).Count == 0 && !_armies.FactionArmies.ContainsKey(key)) continue;
                DataNode spec = _factions.Polities[key];
                list.Add(new CustomFaction { Key = key, Label = spec["label"].Text(), Glyph = spec["glyph"].Text(), Region = spec["region"].Text() });
            }
            return list;
        }

        /// <summary>:111 kitKindsOf(faction): one faction's.</summary>
        public List<string> KitKindsOf(string faction) => KitKindsOf(new[] { faction });

        /// <summary>:111 kitKindsOf(faction or factions): the outfit kinds a side's men wear: its fighters' kits and its period armies' ranks'.</summary>
        public List<string> KitKindsOf(IReadOnlyList<string> factions)
        {
            var kinds = new OrderedSet<string>();
            for (int f = 0; f < factions.Count; f++)
            {
                string key = _factions.PolityKey(factions[f]);
                List<RosterCard> cards = _roster.CardsOf(key);
                for (int i = 0; i < cards.Count; i++) if (!string.IsNullOrEmpty(cards[i].Inputs.Outfit?.Kind)) kinds.Add(cards[i].Inputs.Outfit.Kind);
                if (key == null || !_armies.FactionArmies.TryGetValue(key, out List<string> entries)) continue;
                for (int e = 0; e < entries.Count; e++)
                {
                    List<(string Army, string Rank)> ranks = _armies.EntryRanks(entries[e]);
                    for (int r = 0; r < ranks.Count; r++)
                    {
                        DataNode rank = _scenarios.RankOf(ranks[r].Army, ranks[r].Rank);
                        if (!rank.Has("kinds")) continue;
                        for (int k = 0; k < rank["kinds"].Count; k++) kinds.Add(rank["kinds"][k].Text());
                    }
                }
            }
            var list = new List<string>();
            foreach (string kind in kinds) list.Add(kind); // js-for-of (a Set spread)
            return list;
        }

        /// <summary>:121 sideFactions(battle, corner): its own faction first, then its allies.</summary>
        public static List<string> SideFactions(LevelPlain battle, string corner)
        {
            var list = new List<string> { Str(battle["factions"][corner]) };
            LevelPlain allies = battle["allies"][corner];
            for (int i = 0; i < allies.Count && allies.Kind == LevelPlain.Kinds.Array; i++) list.Add(Str(allies[i]));
            return list;
        }

        /// <summary>:127 rankSeedOf(id): `(hash * 31 + code) >>> 0` over the id's code points (each one's first UTF-16 unit), from 17.</summary>
        public static uint RankSeedOf(string id)
        {
            uint hash = 17;
            for (int i = 0; i < id.Length; i++)
            {
                hash = unchecked(hash * 31u + id[i]);
                if (char.IsHighSurrogate(id[i]) && i + 1 < id.Length && char.IsLowSurrogate(id[i + 1])) i++;
            }
            return hash;
        }

        /// <summary>
        /// :138 customUnitsOf(faction): a faction's units, first each rank of its period armies in each style ("army.rank.style", made each from
        /// a seed of his own), then each of its fighters on foot and again on his horse where he can ("warrior", "warrior.horse"); each known
        /// again by its tag (`matches`), every man raised for the faction (`polity`).
        /// </summary>
        public List<SetupUnit> CustomUnitsOf(string faction)
        {
            faction = _factions.PolityKey(faction) ?? faction;
            string polity = faction;
            bool known = _factions.Polity(faction) != null;
            BodyInputs Raised(BodyInputs inputs) => known ? _scenarios.Cast.With(inputs, ("polity", polity)) : inputs;
            var units = new List<SetupUnit>();
            if (faction != null && _armies.FactionArmies.TryGetValue(faction, out List<string> entries))
            {
                for (int e = 0; e < entries.Count; e++)
                {
                    List<(string Army, string Rank)> ranks = _armies.EntryRanks(entries[e]);
                    for (int r = 0; r < ranks.Count; r++)
                    {
                        string army = ranks[r].Army, rankKey = ranks[r].Rank;
                        DataNode rank = _scenarios.RankOf(army, rankKey);
                        DataNode styles = rank["styles"];
                        for (int s = 0; s < styles.Count; s++)
                        {
                            string style = styles[s].Text();
                            string id = RandomArmy.RankUnitId(army, rankKey, style);
                            units.Add(new SetupUnit
                            {
                                Id = id, Army = army, Rank = rankKey, Style = style, Faction = faction,
                                Label = styles.Count > 1 ? rank["label"].Text() + " · " + _muster.StyleLabel(style) : rank["label"].Text(),
                                Mounted = rank.Has("mounted") && Muster.JsTruthy(rank["mounted"]),
                                Shoots = _muster.StyleRanged(style),
                                MakeAt = index => Raised(_armies.RankMan(army, rankKey, style, Rng.Seeded((double)RankSeedOf(id) + index))),
                                Matches = inputs => inputs.RankUnit == id,
                            });
                        }
                    }
                }
            }
            List<RosterCard> cards = _roster.CardsOf(faction);
            for (int c = 0; c < cards.Count; c++)
            {
                RosterCard warrior = cards[c];
                bool rides = HorsesFns.CanRide(_t, _memo, warrior.Inputs);
                bool bolted = HorsesFns.BoltedOn(_t, _memo, warrior.Inputs);
                bool[] ways = { false, true };
                for (int w = 0; w < ways.Length; w++)
                {
                    bool mounted = ways[w];
                    if (mounted ? !rides : bolted) continue;
                    units.Add(new SetupUnit
                    {
                        Id = mounted && !bolted ? warrior.Key + ".horse" : warrior.Key,
                        Warrior = warrior.Key,
                        Faction = faction,
                        // (A unit in the faction's look was its warrior's own unit before the factions had looks: a battle kept then names it so.)
                        Was = warrior.Look ? (mounted && !bolted ? warrior.Unit + ".horse" : warrior.Unit) : null,
                        Label = warrior.Title,
                        Mounted = mounted,
                        Shoots = _muster.StyleRanged(warrior.Inputs.Style),
                        // (A unit of the card's men: each his own about the card's man, cast.js variedMan, seeded by his place in it.)
                        MakeAt = index => Raised(_scenarios.Cast.VariedMan(BodyInputs.JsWith(BodyInputsClone.Of(warrior.Inputs), ("mounted", mounted), ("rosterKey", warrior.Key)), Rng.Seeded((double)RankSeedOf(warrior.Key) + index))),
                        Matches = inputs => inputs.RosterKey == warrior.Key && HorsesFns.IsMounted(_t, _memo, inputs) == mounted,
                    });
                }
            }
            return units;
        }

        /// <summary>:139 customUnitsOf([factions]): each one's units in turn, a unit two of them share the first's.</summary>
        public List<SetupUnit> CustomUnitsOf(IReadOnlyList<string> factions)
        {
            var seen = new OrderedSet<string>();
            var units = new List<SetupUnit>();
            for (int f = 0; f < factions.Count; f++)
            {
                List<SetupUnit> own = CustomUnitsOf(factions[f]);
                for (int i = 0; i < own.Count; i++) if (seen.Add(own[i].Id)) units.Add(own[i]);
            }
            return units;
        }

        /// <summary>:237 savedUnits(side, known): one unit for each unit of men loaded from a saved setup that the side's factions lack.</summary>
        private List<SetupUnit> SavedUnits(LevelPlain side, List<SetupUnit> known)
        {
            var units = new OrderedMap<string, SetupUnit>();
            LevelPlain men = side["men"];
            for (int i = 0; i < men.Count && men.Kind == LevelPlain.Kinds.Array; i++)
            {
                LevelPlain man = men[i];
                // (`units.has(man.unit)`, `unit.id === man.unit`: a unit that is no string is none of the units, each such its own.)
                string unitKey = Str(man["unit"]) ?? "\0" + PropertyKey(man["unit"]);
                if (!man["inputs"].Truthy || units.ContainsKey(unitKey) || Some(known, unit => unit.Id == unitKey)) continue;
                LevelPlain model = man["inputs"];
                BodyInputs inputs = InputsOf(model);
                string outfitLabel = JsObj.At(_t.Outfits.Outfits, inputs.Outfit?.Kind)?.Label ?? inputs.Name;
                string styleLabel = inputs.Style != null && _t.Moves.Styles.TryGetValue(inputs.Style, out StyleSpec style) ? style.Label : null;
                units[unitKey] = new SetupUnit
                {
                    Id = Str(man["unit"]), Saved = true,
                    Label = (outfitLabel ?? "undefined") + (!string.IsNullOrEmpty(styleLabel) ? " · " + styleLabel : ""),
                    Mounted = HorsesFns.IsMounted(_t, _memo, inputs),
                    Shoots = _muster.StyleRanged(inputs.Style),
                    MakeAt = _ => BodyInputsClone.Of(InputsOf(model)),
                    Matches = made => _editor.ManUnitKeyOf(made) == unitKey,
                };
            }
            var list = new List<SetupUnit>();
            foreach (KeyValuePair<string, SetupUnit> unit in units) list.Add(unit.Value); // js-for-of (a Map's values)
            return list;
        }

        // ---- The level ---------------------------------------------------------------------------------------------------------------------

        /// <summary>:262 groundCaps(level): CUSTOM_BATTLE.caps, a side no more than the smaller side's zone holds at `packing` m² a man, never under `least`; and (Unity's
        /// own) never more than can stand there a body's width apart: a narrow floor takes the men it has room for.</summary>
        public (double Side, double Total) GroundCaps(ScenarioLevel level)
        {
            double holds = double.PositiveInfinity, stand = double.PositiveInfinity;
            for (int c = 0; c < Corners.Length; c++)
            {
                SetupZone zone = _muster.ZoneOf(level, Corners[c]);
                stand = Js.Min(stand, Muster.Standing(zone));
                holds = Js.Min(holds, Math.Floor(((zone.X[1] - zone.X[0]) * (zone.Z[1] - zone.Z[0])) / _c["packing"].Number()));
            }
            DataNode caps = _c["caps"], least = _c["least"];
            double side = Js.Min(stand, Js.Max(least["side"].Number(), Js.Min(caps["side"].Number(), holds)));
            return (side, Js.Min(2 * stand, Js.Max(least["total"].Number(), Js.Min(caps["total"].Number(), 2 * side))));
        }

        /// <summary>:273 customOrder(arena): CUSTOM_BATTLE.order, its front a share of the floor's half-length.</summary>
        private LevelPlain CustomOrder(DataNode arena)
        {
            DataNode order = _c["order"];
            double front = Js.Max(_muster.Neutral, Js.Min(order["frontMost"].Number(), arena["halfX"].Number() * order["frontShare"].Number()));
            return LevelPlain.Object(("front", LevelPlain.Of(front)), ("spacing", LevelPlain.From(order["spacing"])), ("rowSpacing", LevelPlain.From(order["rowSpacing"])),
                ("perRow", LevelPlain.From(order["perRow"])), ("shootersFront", LevelPlain.From(order["shootersFront"])), ("wings", LevelPlain.Object()));
        }

        /// <summary>
        /// i18n/words.js:39 tname(english) at the module's default language ('en', words.js:10): the English itself (:41), as Game's
        /// GameWords.TName (B3-S; a Content type may not call Game's). Its Chinese (i18n/names.js NAMES_ZH, read from :42 once setLang('zh'))
        /// is the UI layer's, not the simulation's (delegated 2026-12-11, D40; GameWords' header): never reached here (needs/b6d.md).
        /// </summary>
        private static string TName(string english) => english ?? "";

        /// <summary>
        /// :283 customLevel(battle): the level a custom battle is: its place and floor, each side drawn up as CUSTOM_BATTLE.order, its own units,
        /// caps, sides' names, and its cast; `places` each side's men where he put them, `leaders`, `generated` and `edits` for the setup screen.
        /// </summary>
        public CustomLevel CustomLevelOf(LevelPlain battle)
        {
            DataNode map = MapOf(battle);
            var held = new OrderedMap<string, List<string>>();
            for (int c = 0; c < Corners.Length; c++) held[Corners[c]] = SideFactions(battle, Corners[c]);
            var units = new OrderedMap<string, List<SetupUnit>>();
            for (int c = 0; c < Corners.Length; c++)
            {
                List<SetupUnit> own = CustomUnitsOf(held[Corners[c]]);
                var all = new List<SetupUnit>(own);
                all.AddRange(SavedUnits(battle["sides"][Corners[c]], own));
                units[Corners[c]] = all;
            }
            // (A side of several factions is named by all of them, each kept English in the data: "Romans · Goths", SEP between.)
            List<string> LabelsOf(string corner)
            {
                var labels = new List<string>();
                List<string> keys = held[corner];
                for (int i = 0; i < keys.Count; i++) labels.Add(_factions.Polity(_factions.PolityKey(keys[i]))?["label"].Text() ?? corner);
                return labels;
            }
            string Named(string corner, string lang)
            {
                List<string> labels = LabelsOf(corner);
                for (int i = 0; i < labels.Count; i++) labels[i] = lang == "zh" ? TName(labels[i]) : labels[i];
                return string.Join(lang == "zh" ? "与" : " & ", labels);
            }
            string label = map["label"].Text();
            var entries = new List<(string, LevelPlain)>
            {
                ("title", LevelPlain.From(_c["title"])),
                ("place", LevelPlain.Of(label)),
                ("blurb", LevelPlain.Object(("en", LevelPlain.Of(Named("red", "en") + " against " + Named("blue", "en") + ", on the " + label.ToLowerInvariant() + ".")),
                    ("zh", LevelPlain.Of(Named("red", "zh") + "对阵" + Named("blue", "zh") + "，战于" + TName(label) + "。")))),
                ("scene", LevelPlain.Of(HasMap(PropertyKey(battle["map"])) ? Str(battle["map"]) ?? PropertyKey(battle["map"]) : First["map"].Text())),
                // `arena: { ...map.arena }`: its keys, the works (a ground made in code) the very object.
                ("arena", WorksOf(map) is Works works ? LevelPlain.From(map["arena"]).With(("works", LevelPlain.OfWorks(works))) : LevelPlain.From(map["arena"])),
            };
            if (map.Has("zones") && Muster.JsTruthy(map["zones"])) entries.Add(("zones", LevelPlain.From(map["zones"])));
            if (map.Has("middle")) entries.Add(("middle", LevelPlain.From(map["middle"])));
            if (map.Has("weathers") && Muster.JsTruthy(map["weathers"]))
            {
                LevelPlain weather = battle["weather"].IsNullish ? LevelPlain.From(map["weathers"][0]["key"]) : battle["weather"];
                entries.Add(("weather", LevelPlain.Object(("town", LevelPlain.Object(("name", weather))))));
            }
            // (Unity's own, 12-25: a ground of DryOrRain says the weather picked on it as the others do, its dry day too (the menu's tests: the weather chosen is
            // the bout's). A name only: nothing in the simulation reads it, so a dry battle is fought as before; a battle with no weather says none, as before)
            else if (battle["weather"].Kind == LevelPlain.Kinds.String && CustomWeathersOf(PropertyKey(battle["map"])).Count > 0)
                entries.Add(("weather", LevelPlain.Object(("town", LevelPlain.Object(("name", battle["weather"]))))));
            // (Unity's own, 12-25, the coordinator's word: a custom battle's rain is the simulation's rain, the rule the battle cards set: wet matches. Until
            // now the weather was a name only the picture read, the canal town's Showers too. No mud, no sight: the simulation knows neither from the weather)
            if (battle["weather"].Kind == LevelPlain.Kinds.String && battle["weather"].Text() == RainKey && CustomWeathersOf(PropertyKey(battle["map"])).Count > 0)
                entries.Add(("rules", LevelPlain.Object(("rain", LevelPlain.Of(true)))));
            entries.Add(("camera", LevelPlain.From(map["camera"])));
            entries.Add(("formation", LevelPlain.Object(("red", CustomOrder(map["arena"])), ("blue", CustomOrder(map["arena"])))));
            var sideNames = new List<(string, LevelPlain)>();
            for (int c = 0; c < Corners.Length; c++) sideNames.Add((Corners[c], LevelPlain.Of(string.Join(Sep, LabelsOf(Corners[c])))));
            entries.Add(("sideNames", LevelPlain.Object(sideNames.ToArray())));
            entries.Add(("factions", LevelPlain.Spread(battle["factions"], null)));
            var allies = new List<(string, LevelPlain)>();
            for (int c = 0; c < Corners.Length; c++)
            {
                var rest = new List<LevelPlain>();
                for (int i = 1; i < held[Corners[c]].Count; i++) rest.Add(LevelPlain.Of(held[Corners[c]][i]));
                allies.Add((Corners[c], LevelPlain.Array(rest)));
            }
            entries.Add(("allies", LevelPlain.Object(allies.ToArray())));
            entries.Add(("custom", LevelPlain.Of(true)));
            entries.Add(("fighters", LevelPlain.Array(new List<LevelPlain>())));
            if (battle["guards"].Truthy) entries.Add(("guards", LevelPlain.Spread(battle["guards"], null)));
            var level = new ScenarioLevel { Key = Key, Data = LevelPlain.Object(entries.ToArray()), Units = units };
            // The men a side has: those loaded with their own inputs, and those of a unit it has.
            var men = new OrderedMap<string, List<LevelPlain>>();
            for (int c = 0; c < Corners.Length; c++)
            {
                string corner = Corners[c];
                LevelPlain given = battle["sides"][corner]["men"];
                if (given.Kind != LevelPlain.Kinds.Array) throw new InvalidOperationException("custombattle.js:316 customLevel: battle.sides." + corner + ".men is no array (the source's TypeError)");
                var kept = new List<LevelPlain>();
                for (int i = 0; i < given.Count; i++)
                {
                    LevelPlain man = given[i];
                    string unitKey = Str(man["unit"]);
                    if (man["inputs"].Truthy || Some(units[corner], unit => unitKey != null && unit.Id == unitKey)) kept.Add(man);
                }
                men[corner] = kept;
            }
            // A man of a side who leads it (`leads`) bears its standard and commands it, unless he is the man played; a man loaded from a saved
            // setup is his saved inputs, not his unit made again.
            BodyInputs MadeMan(string corner, LevelPlain man, int index)
            {
                BodyInputs inputs;
                if (man["inputs"].Truthy) inputs = BodyInputsClone.Of(InputsOf(man["inputs"]));
                else
                {
                    string unitKey = Str(man["unit"]);
                    SetupUnit unit = Find(units[corner], each => unitKey != null && each.Id == unitKey);
                    inputs = unit.MakeAt(index);
                }
                LevelPlain lead = battle["lead"];
                bool played = Str(lead["corner"]) == corner && lead["index"].Kind == LevelPlain.Kinds.Number && lead["index"].Number() == index;
                return man["leads"].Truthy && !played ? _scenarios.Cast.With(inputs, ("leads", true)) : inputs;
            }
            // Each unit's edits (unitedit.js: fed, armour, women) over its men, as the setup screen's unit editor left them.
            List<BodyInputs> MadeSide(string corner)
            {
                string KeyOf(BodyInputs inputs) => Find(units[corner], unit => unit.Matches(inputs))?.Id ?? _editor.ManUnitKeyOf(inputs);
                var made = new List<BodyInputs>();
                for (int i = 0; i < men[corner].Count; i++) made.Add(MadeMan(corner, men[corner][i], i));
                LevelPlain edits = battle["sides"][corner]["edits"];
                for (int k = 0; k < edits.Keys.Count && edits.Kind == LevelPlain.Kinds.Object; k++) made = _editor.ApplyUnitEdit(made, edits.Keys[k], EditOf(edits[edits.Keys[k]]), KeyOf);
                // (Unity's own: what the player changed of a unit, then of a man of it, each laid over the man as made)
                for (int i = 0; i < made.Count; i++)
                {
                    LevelPlain unit = men[corner][i]["unit"];
                    LevelPlain ofUnit = edits.Kind == LevelPlain.Kinds.Object && unit.Kind == LevelPlain.Kinds.String ? edits[unit.Text()][ManBuild.Key] : null;
                    made[i] = ManBuild.Over(ManBuild.Over(made[i], ofUnit), men[corner][i][ManBuild.Key]);
                }
                return made;
            }
            // Each side in its faction's colours (armythemes.js), the blue in its alternate where the two would look alike.
            (double side, double total) = GroundCaps(level);
            LevelPlain themes = _themes.FactionThemes(held["red"], held["blue"], _factions.PolityKey);
            var places = new List<(string, LevelPlain)>();
            var leaders = new List<(string, LevelPlain)>();
            var generated = new List<(string, LevelPlain)>();
            var keptEdits = new List<(string, LevelPlain)>();
            for (int c = 0; c < Corners.Length; c++)
            {
                string corner = Corners[c];
                var at = new List<LevelPlain>();
                int leader = -1;
                for (int i = 0; i < men[corner].Count; i++)
                {
                    at.Add(men[corner][i]["at"]);
                    if (leader < 0 && men[corner][i]["leads"].Truthy) leader = i;
                }
                places.Add((corner, LevelPlain.Array(at)));
                leaders.Add((corner, LevelPlain.Of(leader)));
                generated.Add((corner, LevelPlain.Of(battle["sides"][corner]["generated"].Truthy)));
                LevelPlain edits = battle["sides"][corner]["edits"];
                keptEdits.Add((corner, edits.IsNullish ? LevelPlain.Object() : edits));
            }
            level.Data = level.Data.With(("caps", LevelPlain.Object(("side", LevelPlain.Of(side)), ("total", LevelPlain.Of(total)))), ("themes", themes),
                ("places", LevelPlain.Object(places.ToArray())), ("leaders", LevelPlain.Object(leaders.ToArray())), ("generated", LevelPlain.Object(generated.ToArray())),
                ("edits", LevelPlain.Object(keptEdits.ToArray())));
            level.Themes = themes;
            ArmyFlag FlagOf(string corner) => held[corner].Count > 0 ? _themes.Flags.OfFaction(_factions.PolityKey(held[corner][0])) : null;
            level.Cast = _ =>
            {
                var sides = new CastSides();
                for (int c = 0; c < Corners.Length; c++) sides[Corners[c]] = MadeSide(Corners[c]);
                // (Each under its faction's flag, ArmyFlags; two of one flag keep the sides' colours, to be told apart.)
                ArmyFlag red = FlagOf("red"), blue = FlagOf("blue");
                return red != null && red == blue ? _themes.ThemedSides(sides, themes) : _themes.Flagged(_themes.ThemedSides(sides, themes), red, blue);
            };
            return new CustomLevel { Level = level, SideCap = side, TotalCap = total, Made = MadeSide };
        }

        /// <summary>A unit's edit as applyUnitEdit reads it: `fed` and `women` numbers (any other value is no number), `armour` `{ kind, key }`.</summary>
        private static UnitEditChange EditOf(LevelPlain edit) => new UnitEditChange
        {
            Fed = edit["fed"].NumberOrNull,
            Women = edit["women"].NumberOrNull,
            Armour = edit["armour"].Truthy ? new ArmourSet(Str(edit["armour"]["kind"]), Str(edit["armour"]["key"])) : null,
        };

        /// <summary>:345 customCounts(side): how many of each unit a side has.</summary>
        public static OrderedMap<string, double> CustomCounts(LevelPlain side)
        {
            var counts = new OrderedMap<string, double>();
            LevelPlain men = side["men"];
            for (int i = 0; i < men.Count; i++)
            {
                string unit = PropertyKey(men[i]["unit"]);
                counts[unit] = (counts.TryGetValue(unit, out double had) ? had : 0) + 1;
            }
            return counts;
        }

        // ---- Settling ----------------------------------------------------------------------------------------------------------------------

        /// <summary>:351 isPlainInputs(value): an object (not an array) with a string `style`.</summary>
        private static bool IsPlainInputs(LevelPlain value)
        {
            if (value.Kind == LevelPlain.Kinds.Record) return value.Inputs.Style != null;
            return value.Kind == LevelPlain.Kinds.Object && value["style"].Kind == LevelPlain.Kinds.String;
        }

        /// <summary>Number.isInteger(x).</summary>
        private static bool IsInteger(double x) => !double.IsNaN(x) && !double.IsInfinity(x) && Math.Floor(x) == x;

        private static bool Finite(LevelPlain v) => v.Kind == LevelPlain.Kinds.Number && !double.IsNaN(v.Number()) && !double.IsInfinity(v.Number());

        /// <summary>:352 unitShare(value, [least, most]): a finite number held to its bounds, else undefined (null).</summary>
        private static double? UnitShare(LevelPlain value, double least = 0, double most = 1) => Finite(value) ? Js.Max(least, Js.Min(most, value.Number())) : (double?)null;

        /// <summary>A unit's or a man's own build, kept where it is one this game can make.</summary>
        private LevelPlain BuildOf(LevelPlain of) => ManBuild.Settled(of[ManBuild.Key], style => _t.Moves.Styles.ContainsKey(style), kit => JsObj.At(_t.Outfits.Outfits, kit) != null);

        /// <summary>:355 settledEdits(edits): a side's unit edits kept to what the editor can set.</summary>
        private LevelPlain SettledEdits(LevelPlain edits)
        {
            var kept = new List<(string, LevelPlain)>();
            if (edits.Kind != LevelPlain.Kinds.Object && edits.Kind != LevelPlain.Kinds.Array) return LevelPlain.Object();
            double[] range = _editor.FedRange();
            int count = edits.Kind == LevelPlain.Kinds.Array ? edits.Count : edits.Keys.Count;
            for (int i = 0; i < count; i++)
            {
                string unit = edits.Kind == LevelPlain.Kinds.Array ? Js.NumberToString(i) : edits.Keys[i];
                LevelPlain edit = edits.Kind == LevelPlain.Kinds.Array ? edits[i] : edits[unit];
                double? fed = UnitShare(edit["fed"], range[0], range[1]);
                double? women = UnitShare(edit["women"]);
                LevelPlain armour = edit["armour"];
                string kind = Str(armour["kind"]);
                bool kit = kind != null && JsObj.At(_t.Outfits.Outfits, kind) != null && armour["key"].Kind == LevelPlain.Kinds.String;
                var one = new List<(string, LevelPlain)>();
                if (fed != null) one.Add(("fed", LevelPlain.Of(fed.Value)));
                if (kit) one.Add(("armour", LevelPlain.Object(("kind", LevelPlain.Of(kind)), ("key", armour["key"]))));
                if (women != null) one.Add(("women", LevelPlain.Of(women.Value)));
                if (BuildOf(edit) is LevelPlain build) one.Add((ManBuild.Key, build));
                if (one.Count > 0) kept.Add((unit, LevelPlain.Object(one.ToArray())));
            }
            return LevelPlain.Object(kept.ToArray());
        }

        /// <summary>
        /// :373 settleBattle(battle): a battle kept inside its bounds: a known map and factions (allies known, none twice nor its own, at most
        /// CUSTOM_BATTLE.allies), each side's men only of its factions' units, every man in his side's ground, no more men than the caps (a side
        /// over its cap, then the bigger side over the total, loses its last). A man played left out is his side's general instead, else its first.
        /// </summary>
        public LevelPlain SettleBattle(LevelPlain battle)
        {
            battle ??= LevelPlain.Undefined;
            DataNode first = First;
            var factions = new OrderedSet<string>();
            List<CustomFaction> offered = CustomFactions();
            for (int i = 0; i < offered.Count; i++) factions.Add(offered[i].Key);
            string mapKey = PropertyKey(battle["map"]);
            string map = HasMap(mapKey) ? mapKey : first["map"].Text();
            var settledFactions = new OrderedMap<string, string>();
            for (int c = 0; c < Corners.Length; c++)
            {
                string key = _factions.PolityKey(Str(battle["factions"][Corners[c]]));
                settledFactions[Corners[c]] = key != null && factions.Contains(key) ? key : first["factions"][Corners[c]].Text();
            }
            LevelPlain rolls = battle["rolls"];
            double rollsKept = rolls.Kind == LevelPlain.Kinds.Number && IsInteger(rolls.Number()) && rolls.Number() >= 0 ? rolls.Number() : 0;
            double tier = Finite(battle["tier"]) ? Js.Max(0, Js.Min(1, battle["tier"].Number())) : first["tier"].Number();
            DataNode budget = _c["budget"];
            double budgetScale = Finite(battle["budgetScale"]) ? Js.Max(budget[0].Number(), Js.Min(budget[1].Number(), battle["budgetScale"].Number())) : 1;
            var allies = new OrderedMap<string, List<string>>();
            for (int c = 0; c < Corners.Length; c++)
            {
                string corner = Corners[c];
                LevelPlain given = battle["allies"][corner];
                var unique = new OrderedSet<string>();
                var keptAllies = new List<string>();
                if (given.Kind == LevelPlain.Kinds.Array)
                {
                    var keys = new List<string>();
                    for (int i = 0; i < given.Count; i++) keys.Add(_factions.PolityKey(Str(given[i])));
                    for (int i = 0; i < keys.Count; i++)
                    {
                        if (!unique.Add(keys[i] ?? "\0null")) continue;
                        if (keys[i] != null && factions.Contains(keys[i]) && keys[i] != settledFactions[corner] && keptAllies.Count < _c["allies"].Number()) keptAllies.Add(keys[i]);
                    }
                }
                allies[corner] = keptAllies;
            }
            List<DataNode> weathers = CustomWeathersOf(map);
            LevelPlain weather = LevelPlain.Null;
            if (weathers.Count > 0)
            {
                bool known = false;
                for (int i = 0; i < weathers.Count && !known; i++) known = battle["weather"].Kind == LevelPlain.Kinds.String && weathers[i]["key"].Text() == battle["weather"].Text();
                weather = known ? battle["weather"] : LevelPlain.From(weathers[0]["key"]);
            }
            LevelPlain FactionsPlain() => LevelPlain.Object(("red", LevelPlain.Of(settledFactions["red"])), ("blue", LevelPlain.Of(settledFactions["blue"])));
            LevelPlain AlliesPlain() => LevelPlain.Object(("red", Strings(allies["red"])), ("blue", Strings(allies["blue"])));
            LevelPlain Head(LevelPlain sides, LevelPlain lead) => LevelPlain.Object(("version", LevelPlain.Of(1)), ("map", LevelPlain.Of(map)), ("weather", weather), ("factions", FactionsPlain()),
                ("allies", AlliesPlain()), ("sides", sides), ("lead", lead), ("rolls", LevelPlain.Of(rollsKept)), ("tier", LevelPlain.Of(tier)), ("budgetScale", LevelPlain.Of(budgetScale)));
            LevelPlain empty = LevelPlain.Object(("red", LevelPlain.Object(("men", LevelPlain.Array(new List<LevelPlain>())))), ("blue", LevelPlain.Object(("men", LevelPlain.Array(new List<LevelPlain>())))));
            CustomLevel level = CustomLevelOf(Head(empty, LevelPlain.Null));
            // (Each side's men kept, by their index in the battle given: the man played found again among them.)
            var keptFrom = new OrderedMap<string, List<int>>();
            var sideMen = new OrderedMap<string, List<LevelPlain>>();
            var sideRest = new OrderedMap<string, List<(string, LevelPlain)>>();
            for (int c = 0; c < Corners.Length; c++)
            {
                string corner = Corners[c];
                var knownIds = new OrderedSet<string>();
                var renamed = new OrderedMap<string, string>();
                List<SetupUnit> units = level.Units[corner];
                for (int i = 0; i < units.Count; i++) knownIds.Add(units[i].Id);
                for (int i = 0; i < units.Count; i++) if (!string.IsNullOrEmpty(units[i].Was)) renamed[units[i].Was] = units[i].Id;
                LevelPlain given = battle["sides"][corner]["men"];
                var kept = new List<(int Index, LevelPlain Man)>();
                for (int index = 0; index < given.Count && given.Kind == LevelPlain.Kinds.Array; index++)
                {
                    LevelPlain man = given[index];
                    string unit = Str(man["unit"]);
                    // (An old unit id, the warrior's own, kept from before the factions had looks: the faction's look of him.)
                    if (man.Truthy && !(unit != null && knownIds.Contains(unit)) && unit != null && renamed.TryGetValue(unit, out string now)) man = man.With(("unit", LevelPlain.Of(now)));
                    unit = Str(man["unit"]);
                    bool knownUnit = unit != null && knownIds.Contains(unit);
                    // (A man loaded from a saved setup, `inputs` his own, is kept whatever his unit: it is the setup's.)
                    if (!(knownUnit || (unit != null && IsPlainInputs(man["inputs"])))) continue;
                    LevelPlain at = man["at"];
                    bool finite = at.Kind == LevelPlain.Kinds.Array;
                    for (int i = 0; i < at.Count && finite; i++) finite = Finite(at[i]);
                    if (!finite) continue;
                    kept.Add((index, man));
                }
                if (kept.Count > level.SideCap) kept.RemoveRange((int)Js.Max(0, level.SideCap), kept.Count - (int)Js.Max(0, level.SideCap));
                var from = new List<int>();
                var men = new List<LevelPlain>();
                // (the side brought in as it is drawn up: each man held at the zone's edge by himself, a side put past it stood all on one spot and was thrown apart at the start)
                var asked = new List<double[]>();
                var rides = new List<bool>();
                for (int i = 0; i < kept.Count; i++)
                {
                    LevelPlain at = kept[i].Man["at"];
                    asked.Add(new[] { at[0].Number(), at[1].NumberOrNull ?? 0 });
                    string unit = Str(kept[i].Man["unit"]);
                    SetupUnit his = units.Find(each => each.Id == unit);
                    rides.Add(his != null && his.Mounted);
                }
                List<double[]> placed = _muster.IntoZoneWhole(level.Level, corner, asked, rides);
                for (int i = 0; i < kept.Count; i++)
                {
                    from.Add(kept[i].Index);
                    LevelPlain man = kept[i].Man;
                    var entry = new List<(string, LevelPlain)> { ("unit", man["unit"]), ("at", Point(placed[i])) };
                    if (man["leads"].Kind == LevelPlain.Kinds.Bool && man["leads"].Bool()) entry.Add(("leads", LevelPlain.Of(true)));
                    if (IsPlainInputs(man["inputs"])) entry.Add(("inputs", man["inputs"]));
                    if (BuildOf(man) is LevelPlain build) entry.Add((ManBuild.Key, build));
                    men.Add(LevelPlain.Object(entry.ToArray()));
                }
                keptFrom[corner] = from;
                sideMen[corner] = men;
                LevelPlain side = battle["sides"][corner];
                string formation = Str(side["formation"]);
                bool knownFormation = formation == "level" || formation == "hand" || (formation != null && _muster.M["formations"].Has(formation));
                var rest = new List<(string, LevelPlain)> { ("formation", LevelPlain.Of(knownFormation ? formation : "level")) };
                // (A side the game rolled, not set up by hand: the enemy's is rolled again to the player's side's cost when that changes.)
                if (side["generated"].Kind == LevelPlain.Kinds.Bool && side["generated"].Bool()) rest.Add(("generated", LevelPlain.Of(true)));
                LevelPlain edits = SettledEdits(side["edits"]);
                if (edits.Keys.Count > 0) rest.Add(("edits", edits));
                sideRest[corner] = rest;
            }
            while (sideMen["red"].Count + sideMen["blue"].Count > level.TotalCap)
            {
                string bigger = sideMen["red"].Count >= sideMen["blue"].Count ? "red" : "blue";
                sideMen[bigger].RemoveAt(sideMen[bigger].Count - 1);
            }
            LevelPlain settledLead = LevelPlain.Null;
            LevelPlain lead = battle["lead"];
            string leadCorner = Str(lead["corner"]);
            if (lead.Truthy && leadCorner != null && Array.IndexOf(Corners, leadCorner) >= 0 && lead["index"].Kind == LevelPlain.Kinds.Number && IsInteger(lead["index"].Number()) && lead["index"].Number() >= 0
                && lead["index"].Number() < LengthOf(battle["sides"][leadCorner]["men"]))
            {
                List<LevelPlain> men = sideMen[leadCorner];
                int at = keptFrom[leadCorner].IndexOf((int)lead["index"].Number());
                int leader = -1;
                for (int i = 0; i < men.Count && leader < 0; i++) if (men[i]["leads"].Truthy) leader = i;
                int index = at >= 0 && at < men.Count ? at : (int)Js.Max(0, leader);
                if (index < men.Count) settledLead = LevelPlain.Object(("corner", LevelPlain.Of(leadCorner)), ("index", LevelPlain.Of(index)));
            }
            var sides = new List<(string, LevelPlain)>();
            for (int c = 0; c < Corners.Length; c++)
            {
                var side = new List<(string, LevelPlain)> { ("men", LevelPlain.Array(sideMen[Corners[c]])) };
                side.AddRange(sideRest[Corners[c]]);
                sides.Add((Corners[c], LevelPlain.Object(side.ToArray())));
            }
            return Head(LevelPlain.Object(sides.ToArray()), settledLead);
        }

        /// <summary>`x?.length ?? 0` of a list (an array's length; a string's too, as the source's).</summary>
        private static double LengthOf(LevelPlain list) => list.Kind == LevelPlain.Kinds.Array ? list.Count : list.Kind == LevelPlain.Kinds.String ? list.Text().Length : 0;

        // ---- A side made afresh ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// :440 freshSide(map, faction(s), corner, { men, tier, budget, seed }): a side made afresh: a random army of each of its factions (the men
        /// or the budget shared out evenly), its men made as the battle makes them, in the standard layout, its general the man who `leads`.
        /// `{ men, formation: 'hand', generated: true, general }`.
        /// </summary>
        public LevelPlain FreshSide(LevelPlain map, IReadOnlyList<string> held, string corner, double? men = null, double? tier = null, double? budget = null, double? seed = null)
        {
            double menAsked = men ?? First["men"].Number();
            double tierAt = tier ?? First["tier"].Number();
            double seedAt = seed ?? First["seed"].Number();
            var rest = new List<LevelPlain>();
            for (int i = 1; i < held.Count; i++) rest.Add(LevelPlain.Of(held[i]));
            LevelPlain emptyMen = LevelPlain.Object(("men", LevelPlain.Array(new List<LevelPlain>())));
            CustomLevel level = CustomLevelOf(LevelPlain.Object(("map", map), ("factions", LevelPlain.Object(("red", LevelPlain.Of(held[0])), ("blue", LevelPlain.Of(held[0])))),
                ("allies", LevelPlain.Object(("red", LevelPlain.Array(rest)), ("blue", LevelPlain.Array(rest)))), ("sides", LevelPlain.Object(("red", emptyMen), ("blue", emptyMen)))));
            var byId = new OrderedMap<string, SetupUnit>();
            List<SetupUnit> units = level.Units[corner];
            for (int i = 0; i < units.Count; i++) byId[units[i].Id] = units[i];
            var cast = new List<BodyInputs>();
            var unitIds = new List<string>();
            int? lead = null;
            double front = level.Level.Data["formation"][corner]["front"].Number();
            for (int at = 0; at < held.Count; at++)
            {
                // (Each army's men made as the side's: the `index`th of this army is the side's `offset + index`th.)
                int offset = cast.Count;
                double Share(double total) => Math.Floor(total / held.Count) + (at < total % held.Count ? 1 : 0);
                BodyInputs MakeUnit(string id, int index) => id != null && byId.TryGetValue(id, out SetupUnit unit) ? unit.MakeAt(offset + index) : null;
                RolledArmy army = _armies.Roll(held[at], new RandomArmyOptions
                {
                    Men = budget == null ? Share(menAsked) : Share(level.SideCap), Tier = tierAt, Budget = budget == null ? (double?)null : budget.Value / held.Count,
                    Rng = Rng.Seeded(seedAt + at * 7919), Level = level.Level, Corner = corner, Front = front, MakeUnit = MakeUnit,
                });
                for (int index = 0; index < army.Cast.Count; index++)
                {
                    if (army.Units[index] == null || !byId.ContainsKey(army.Units[index])) continue;
                    bool leads = index == army.Lead && lead == null;
                    if (leads) lead = cast.Count;
                    BodyInputs inputs = army.Cast[index];
                    BodyInputs own = _scenarios.Cast.With(inputs);
                    own.JsDelete("leads");
                    cast.Add(leads ? inputs : own);
                    unitIds.Add(army.Units[index]);
                }
            }
            List<double[]> places = _armies.ArmyPlaces(level.Level, corner, cast, lead, front);
            var list = new List<LevelPlain>();
            for (int index = 0; index < cast.Count; index++)
            {
                var entry = new List<(string, LevelPlain)> { ("unit", LevelPlain.Of(unitIds[index])), ("at", places[index] == null ? LevelPlain.Undefined : Point(places[index])) };
                if (index == lead) entry.Add(("leads", LevelPlain.Of(true)));
                list.Add(LevelPlain.Object(entry.ToArray()));
            }
            return LevelPlain.Object(("men", LevelPlain.Array(list)), ("formation", LevelPlain.Of("hand")), ("generated", LevelPlain.Of(true)), ("general", lead.HasValue ? LevelPlain.Of(lead.Value) : LevelPlain.Null));
        }

        /// <summary>:472 sideSeed(roll, faction(s), corner): rankSeedOf("faction+faction.corner.roll") + CUSTOM_BATTLE.first.seed.</summary>
        public double SideSeed(double roll, IReadOnlyList<string> factions, string corner)
        {
            var names = new List<string>();
            for (int i = 0; i < factions.Count; i++) names.Add(factions[i] ?? "");
            return RankSeedOf(string.Join("+", names) + "." + corner + "." + Js.NumberToString(roll)) + First["seed"].Number();
        }

        /// <summary>:520 playerCorner(battle): the man played's side, else red.</summary>
        public static string PlayerCorner(LevelPlain battle) => Str(battle["lead"]["corner"]) ?? (battle["lead"]["corner"].IsNullish ? "red" : PropertyKey(battle["lead"]["corner"]));

        private static string Other(string corner) => corner == "red" ? "blue" : "red";

        /// <summary>`{ ...battle, sides: { ...battle.sides, [corner]: side } }` and any other keys given.</summary>
        private static LevelPlain WithSide(LevelPlain battle, string corner, LevelPlain side, params (string Key, LevelPlain Value)[] more)
        {
            var changes = new List<(string, LevelPlain)>(more);
            changes.Add(("sides", Spread(battle["sides"]).With((corner, side))));
            return battle.With(OrderOf(battle, changes));
        }

        /// <summary>The changes in the order a spread then its keys give them (`{ ...battle, rolls, sides }`: rolls before sides where new).</summary>
        private static (string, LevelPlain)[] OrderOf(LevelPlain battle, List<(string Key, LevelPlain Value)> changes) => changes.ToArray();

        private static LevelPlain Spread(LevelPlain o) => LevelPlain.Spread(o, null);

        private static double Rolls(LevelPlain battle) => battle["rolls"].IsNullish ? 0 : battle["rolls"].Number();

        private double TierOf(LevelPlain battle) => battle["tier"].IsNullish ? First["tier"].Number() : battle["tier"].Number();

        private static double BudgetScaleOf(LevelPlain battle) => battle["budgetScale"].IsNullish ? 1 : battle["budgetScale"].Number();

        private static LevelPlain EmptySide() => LevelPlain.Object(("men", LevelPlain.Array(new List<LevelPlain>())));

        /// <summary>
        /// :478 matchEnemy(battle): the enemy (the side not played) rolled again to cost what the player's side now costs times the budget scale,
        /// if the game rolled it; a side set up by hand, or a player's side of nobody, leaves the battle as it is (the very object).
        /// </summary>
        public LevelPlain MatchEnemy(LevelPlain battle)
        {
            string own = PlayerCorner(battle);
            string enemy = Other(own);
            if (!battle["sides"][enemy]["generated"].Truthy || !(LengthOf(battle["sides"][own]["men"]) > 0)) return battle;
            double rolls = Rolls(battle) + 1;
            double budget = SideCost(WithSide(battle, enemy, EmptySide()), own) * BudgetScaleOf(battle);
            List<string> held = SideFactions(battle, enemy);
            LevelPlain side = FreshSide(battle["map"], held, enemy, budget: budget, tier: TierOf(battle), seed: SideSeed(rolls, held, enemy));
            return SettleBattle(WithSide(battle, enemy, side, ("rolls", LevelPlain.Of(rolls))));
        }

        /// <summary>:490 sideCost(battle, corner): what a side costs to field (silver oz): its men as the battle makes them.</summary>
        public double SideCost(LevelPlain battle, string corner) => _cost.ArmyCostOf(_memo, CustomLevelOf(battle).Cast()[corner]);

        /// <summary>
        /// :499 rollSide(battle, corner): a side rolled afresh at the battle's tier: the player's as many men as it has (`rollMen` where asked), its
        /// general played if he was playing on it, the enemy matched to it again; the enemy's to cost the player's cost times the budget scale.
        /// </summary>
        public LevelPlain RollSide(LevelPlain given, string corner)
        {
            LevelPlain rollMen = given["rollMen"];
            LevelPlain battle = Without(given, "rollMen");
            string own = PlayerCorner(battle);
            double rolls = Rolls(battle) + 1;
            double tier = TierOf(battle);
            List<string> held = SideFactions(battle, corner);
            double seed = SideSeed(rolls, held, corner);
            if (corner != own)
            {
                double budget = SideCost(WithSide(battle, corner, EmptySide()), own) * BudgetScaleOf(battle);
                LevelPlain enemySide = FreshSide(battle["map"], held, corner, budget: budget, tier: tier, seed: seed);
                return SettleBattle(WithSide(battle, corner, enemySide, ("rolls", LevelPlain.Of(rolls))));
            }
            double count = LengthOf(battle["sides"][corner]["men"]);
            double men = rollMen.IsNullish ? (count != 0 ? count : First["men"].Number()) : rollMen.Number();
            LevelPlain side = Without(FreshSide(battle["map"], held, corner, men: men, tier: tier, seed: seed), "generated");
            LevelPlain lead = !battle["lead"].Truthy || Str(battle["lead"]["corner"]) == corner
                ? (side["general"].IsNull ? LevelPlain.Null : LevelPlain.Object(("corner", LevelPlain.Of(corner)), ("index", side["general"])))
                : battle["lead"];
            return MatchEnemy(SettleBattle(WithSide(battle, corner, side, ("rolls", LevelPlain.Of(rolls)), ("lead", lead))));
        }

        /// <summary>:525 firstBattle(): a first visit's battle: the player's side a random army with its general played, the enemy costing as much.</summary>
        public LevelPlain FirstBattle()
        {
            DataNode first = First;
            LevelPlain map = LevelPlain.From(first["map"]);
            LevelPlain factions = LevelPlain.From(first["factions"]);
            var red = new List<string> { first["factions"]["red"].Text() };
            var blue = new List<string> { first["factions"]["blue"].Text() };
            LevelPlain own = FreshSide(map, red, "red", seed: SideSeed(0, red, "red"));
            LevelPlain lead = own["general"].IsNull ? LevelPlain.Null : LevelPlain.Object(("corner", LevelPlain.Of("red")), ("index", own["general"]));
            LevelPlain half = LevelPlain.Object(("map", map), ("factions", factions), ("sides", LevelPlain.Object(("red", own), ("blue", EmptySide()))), ("lead", lead));
            LevelPlain enemy = FreshSide(map, blue, "blue", budget: SideCost(SettleBattle(half), "red"), seed: SideSeed(0, blue, "blue"));
            return SettleBattle(half.With(("sides", LevelPlain.Object(("red", own), ("blue", enemy)))));
        }

        /// <summary>:537 readCustomBattle(storage): the last battle kept (settled), or a first visit's; a storage that cannot be read is no memory.</summary>
        public LevelPlain ReadCustomBattle(ICustomStorage storage)
        {
            try
            {
                string text = storage?.GetItem(_c["storageKey"].Text());
                if (!string.IsNullOrEmpty(text)) return SettleBattle(LevelPlain.From(Data.ParseJson(text, "customBattle")));
            }
            catch (NotPortedException)
            {
                throw;
            }
            catch (Exception)
            {
                // (Private browsing, storage blocked or a garbled entry: start afresh.)
            }
            return FirstBattle();
        }

        /// <summary>:548 writeCustomBattle(battle, storage): keep a battle for the next visit; false where the storage will not keep it.</summary>
        public bool WriteCustomBattle(LevelPlain battle, ICustomStorage storage)
        {
            try
            {
                string text = SettleBattle(battle).Json();
                if (storage == null) throw new NullReferenceException("storage");
                storage.SetItem(_c["storageKey"].Text(), text);
                return true;
            }
            catch (NotPortedException)
            {
                throw;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// :565 changeBattle(battle, { map, factions, allies, weather }): the battle with its map, weather or a side's factions changed: a side that
        /// keeps none of its factions starts afresh (the player's with its general played, the enemy's costing what the player's then costs); the
        /// player's side changed, a rolled enemy is rolled again; any side moved onto a new map drawn up again on it.
        /// </summary>
        public LevelPlain ChangeBattle(LevelPlain battle, LevelPlain map = null, OrderedMap<string, string> factions = null, OrderedMap<string, List<string>> allies = null, LevelPlain weather = null)
        {
            map ??= battle["map"];
            factions ??= new OrderedMap<string, string>();
            allies ??= new OrderedMap<string, List<string>>();
            bool sameMap = SameValue(map, battle["map"]);
            weather ??= sameMap ? battle["weather"] : LevelPlain.Null;
            var was = new OrderedMap<string, List<string>>();
            var held = new OrderedMap<string, List<string>>();
            for (int c = 0; c < Corners.Length; c++)
            {
                string corner = Corners[c];
                was[corner] = SideFactions(battle, corner);
                bool given = factions.TryGetValue(corner, out string named) && named != null;
                var list = new List<string> { given ? named : was[corner][0] };
                if (allies.TryGetValue(corner, out List<string> asked) && asked != null) list.AddRange(asked);
                else if (!(given && named.Length > 0)) for (int i = 1; i < was[corner].Count; i++) list.Add(was[corner][i]);
                held[corner] = list;
            }
            bool Changed(string corner) => Join(held[corner]) != Join(was[corner]);
            bool Afresh(string corner)
            {
                for (int i = 0; i < held[corner].Count; i++) if (was[corner].Contains(held[corner][i])) return false;
                return true;
            }
            LevelPlain FactionsOf() => LevelPlain.Object(("red", LevelPlain.Of(held["red"][0])), ("blue", LevelPlain.Of(held["blue"][0])));
            LevelPlain AlliesOf() => LevelPlain.Object(("red", Strings(held["red"].GetRange(1, held["red"].Count - 1))), ("blue", Strings(held["blue"].GetRange(1, held["blue"].Count - 1))));
            string own = PlayerCorner(battle);
            string enemy = Other(own);
            LevelPlain sides = Spread(battle["sides"]);
            LevelPlain lead = battle["lead"];
            double rolls = Rolls(battle);
            if (Afresh(own))
            {
                rolls += 1;
                LevelPlain fresh = FreshSide(map, held[own], own, tier: TierOf(battle), seed: SideSeed(rolls, held[own], own));
                sides = sides.With((own, fresh));
                lead = battle["lead"].Truthy && !fresh["general"].IsNull ? LevelPlain.Object(("corner", LevelPlain.Of(own)), ("index", fresh["general"])) : LevelPlain.Null;
            }
            if (Afresh(enemy) || (battle["sides"][enemy]["generated"].Truthy && (Changed(own) || Changed(enemy))))
            {
                rolls += 1;
                LevelPlain draft = LevelPlain.Object(("map", map), ("factions", FactionsOf()), ("allies", AlliesOf()), ("sides", LevelPlain.Object((own, sides[own]), (enemy, EmptySide()))), ("lead", lead));
                double budget = SideCost(SettleBattle(draft), own) * BudgetScaleOf(battle);
                sides = sides.With((enemy, FreshSide(map, held[enemy], enemy, budget: budget, tier: TierOf(battle), seed: SideSeed(rolls, held[enemy], enemy))));
            }
            LevelPlain next = SettleBattle(LevelPlain.Object(("map", map), ("weather", weather), ("factions", FactionsOf()), ("allies", AlliesOf()), ("sides", sides), ("lead", lead),
                ("rolls", LevelPlain.Of(rolls)), ("tier", battle["tier"]), ("budgetScale", battle["budgetScale"])));
            // A floor of another size: each side drawn up again in its own order (places on the old floor mean little on the new).
            if (!sameMap)
            {
                CustomLevel level = CustomLevelOf(next);
                LevelPlain nextSides = next["sides"];
                for (int c = 0; c < Corners.Length; c++)
                {
                    string corner = Corners[c];
                    LevelPlain side = nextSides[corner];
                    LevelPlain men = side["men"];
                    var made = new List<BodyInputs>();
                    for (int index = 0; index < men.Count; index++)
                    {
                        LevelPlain man = men[index];
                        if (!man["inputs"].IsNullish) made.Add(InputsOf(man["inputs"]));
                        else
                        {
                            string unitKey = Str(man["unit"]);
                            made.Add(Find(level.Units[corner], unit => unit.Id == unitKey).MakeAt(index));
                        }
                    }
                    // (A side placed by hand, or a random army's: drawn up again in the standard layout, its general centre-back.)
                    int leader = -1;
                    if (Str(next["lead"]["corner"]) == corner) leader = (int)next["lead"]["index"].Number();
                    else for (int i = 0; i < men.Count && leader < 0; i++) if (men[i]["leads"].Truthy) leader = i;
                    List<double[]> places = Str(side["formation"]) == "hand"
                        ? _armies.ArmyPlaces(level.Level, corner, made, leader >= 0 ? leader : (int?)null, level.Level.Data["formation"][corner]["front"].Number())
                        : _muster.DrawUp(level.Level, corner, made, Str(side["formation"]));
                    var moved = new List<LevelPlain>();
                    for (int index = 0; index < men.Count; index++) moved.Add(men[index].With(("at", places[index] == null ? LevelPlain.Undefined : Point(places[index]))));
                    nextSides = nextSides.With((corner, side.With(("men", LevelPlain.Array(moved)))));
                }
                next = next.With(("sides", nextSides));
            }
            return next;
        }

        /// <summary>
        /// :606 customSetup(battle): a battle as the setup screen hands it over to be fought (muster.js musterLevel's setup): its men, every one
        /// placed, the man played, and the battle itself.
        /// </summary>
        public MusterSetup CustomSetup(LevelPlain battle)
        {
            CustomLevel level = CustomLevelOf(battle);
            var places = new OrderedMap<string, List<double[]>>();
            LevelPlain given = level.Level.Data["places"];
            for (int c = 0; c < Corners.Length; c++)
            {
                var list = new List<double[]>();
                LevelPlain at = given[Corners[c]];
                for (int i = 0; i < at.Count; i++) list.Add(at[i].IsUndefined ? null : new[] { at[i][0].NumberOrNull ?? double.NaN, at[i][1].NumberOrNull ?? double.NaN });
                places[Corners[c]] = list;
            }
            return new MusterSetup { Cast = level.Cast(), Places = places, Lead = battle["lead"], Battle = battle };
        }

        // ---- Plain data --------------------------------------------------------------------------------------------------------------------

        /// <summary>A man's own inputs held in a battle: the very BodyInputs (made in C#), or a plain object read from JSON (BodyInputs.Read).</summary>
        public static BodyInputs InputsOf(LevelPlain inputs)
        {
            if (inputs.Kind == LevelPlain.Kinds.Record) return inputs.Inputs;
            return BodyInputs.Read(Data.ParseJson(inputs.Json(), "battle.inputs"), new TableLinks());
        }

        /// <summary>A string value, else null.</summary>
        private static string Str(LevelPlain v) => v.Kind == LevelPlain.Kinds.String ? v.Text() : null;

        /// <summary>A value as a property key (`key in o`, `o[key]`): a string itself, a number as JS writes it, else its name.</summary>
        private static string PropertyKey(LevelPlain v) => v.Kind switch
        {
            LevelPlain.Kinds.String => v.Text(),
            LevelPlain.Kinds.Number => Js.NumberToString(v.Number()),
            LevelPlain.Kinds.Bool => v.Bool() ? "true" : "false",
            LevelPlain.Kinds.Null => "null",
            LevelPlain.Kinds.Undefined => "undefined",
            _ => null,
        };

        private static LevelPlain Strings(IReadOnlyList<string> list)
        {
            var items = new List<LevelPlain>();
            for (int i = 0; i < list.Count; i++) items.Add(LevelPlain.Of(list[i]));
            return LevelPlain.Array(items);
        }

        private static LevelPlain Point(double[] at) => LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of(at[0]), LevelPlain.Of(at[1]) });

        /// <summary>`list.join()`: each string, null and undefined as empty, between commas.</summary>
        private static string Join(List<string> list) => string.Join(",", list.ConvertAll(each => each ?? ""));

        /// <summary>`a === b` for two plain values (a string or a number; objects by identity).</summary>
        private static bool SameValue(LevelPlain a, LevelPlain b)
        {
            if (a.Kind != b.Kind) return false;
            switch (a.Kind)
            {
                case LevelPlain.Kinds.Undefined:
                case LevelPlain.Kinds.Null: return true;
                case LevelPlain.Kinds.String: return a.Text() == b.Text();
                case LevelPlain.Kinds.Number: return a.Number() == b.Number();
                case LevelPlain.Kinds.Bool: return a.Bool() == b.Bool();
                default: return ReferenceEquals(a, b);
            }
        }

        /// <summary>`{ ...o }` without one key (`const { key, ...rest } = o`).</summary>
        private static LevelPlain Without(LevelPlain o, string key)
        {
            var entries = new List<(string, LevelPlain)>();
            for (int i = 0; i < o.Keys.Count; i++) if (o.Keys[i] != key) entries.Add((o.Keys[i], o[o.Keys[i]]));
            return LevelPlain.Object(entries.ToArray());
        }

        private static bool Some<T>(List<T> list, Func<T, bool> test)
        {
            for (int i = 0; i < list.Count; i++) if (test(list[i])) return true;
            return false;
        }

        private static T Find<T>(List<T> list, Func<T, bool> test) where T : class
        {
            for (int i = 0; i < list.Count; i++) if (test(list[i])) return list[i];
            return null;
        }
    }
}
