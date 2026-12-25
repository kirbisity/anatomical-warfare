// src/scenarios.js (slice B6a), line for line: a level as battleOf makes it (:953), its armies drawn apart (:1007-1037), its sides cast from
// the seeded stream with its named men pinned (:2759-2765, cast.js pinNamedSides), and a duel's fighters (:2767 scenarioFighters). The
// levels' data is the module's own (ScenariosTables, gen-scenarios.mjs); a level's code (its `cast`, its wings' `cast`) is ported beside it
// (Scenarios.Casts.cs), each citing its line. A level whose code is not ported here throws NotPortedException naming it: never a level made
// without its cast.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>A level as battleOf returns it: its plain keys (scene, arena, formation, camera, rules, climate ...) and its cast, if a battle.</summary>
    public sealed class ScenarioLevel
    {
        public string Key;
        /// <summary>The level object's plain keys (`cast` and the wings' code aside), as the source's spreads leave them.</summary>
        public LevelPlain Data;
        /// <summary>`level.cast(random)`: the sides, pinned (and themed); null for a duel (`fighters`).</summary>
        public Func<Rng, CastSides> Cast;
        /// <summary>`level.themes` (armythemes.js battleThemes): null where none.</summary>
        public LevelPlain Themes;

        public LevelPlain Arena => Data["arena"];
        public LevelPlain Formation => Data["formation"];
        public LevelPlain Rules => Data["rules"];
        public string Scene => Data["scene"].Kind == LevelPlain.Kinds.String ? Data["scene"].Text() : null;
        public string Climate => Data["climate"].Kind == LevelPlain.Kinds.String ? Data["climate"].Text() : null;
        public LevelPlain Stage => Data["stage"];

        /// <summary>SCENARIOS[key] itself, as the module holds it: what battleOf's spreads keep of it is its own object (Scenarios.ArenaOf, RulesOf).</summary>
        public LevelPlain Source;

        /// <summary>`level.units`: a level's own units for each side (custombattle.js customLevel's; muster.js unitsOf), null where it brings none (B6c).</summary>
        public OrderedMap<string, List<SetupUnit>> Units;

        public ScenarioLevel With(LevelPlain data, Func<Rng, CastSides> cast) => new ScenarioLevel { Key = Key, Data = data, Cast = cast, Themes = Themes, Source = Source, Units = Units };
    }

    public sealed partial class Scenarios
    {
        private readonly Tables _t;
        private readonly CastMakers _cast;
        private readonly DataNode _d;
        private readonly ArmyThemes _themes;
        private readonly OrderedSet<string> _functions = new OrderedSet<string>();
        /// <summary>The getters the levels' data lists, not called (ScenariosTables.Getters): a place's floor (ArenaOf).</summary>
        private readonly OrderedSet<string> _getters = new OrderedSet<string>();

        /// <summary>SCENARIOS' table objects as the Tables hold them (HacsPack.ScenariosOf): what a world holds of a level by reference.</summary>
        private readonly OrderedMap<string, ScenarioObjects> _own;

        /// <summary>The levels fought on a baked floor (P-WIRE); null: every level's floor is its generated tables'.</summary>
        private readonly BakedFloors _baked;

        /// <summary>
        /// The size a set battle is fought at, scenarios.js battleOf's floor: the level's arena widened for its armies (:1021 drawnApart) and capped
        /// by SPREAD.room[scene]. The one rule behind a baked floor's size (BAKED-PLACE.md section 4): an editor's baker calls this for the level
        /// the place is built for, and writes it as the floor's `halfX` and `halfZ`. Throws where the level has no floor.
        /// </summary>
        public (double HalfX, double HalfZ) FoughtSize(string level)
        {
            LevelPlain arena = BattleOf(level, false).Arena;
            if (arena.IsUndefined) throw new ArgumentException("scenarios.js SCENARIOS." + level + " has no arena");
            return (arena["halfX"].Number(), arena["halfZ"].Number());
        }

        public Scenarios(Tables t, CastMakers cast, ScenariosTables tables, ArmyThemes themes, BakedFloors baked = null)
        {
            _baked = baked;
            _t = t;
            _cast = cast;
            _d = tables.Tables;
            _own = HacsPack.ScenariosOf(t, tables);
            _themes = themes;
            _themes.DressFor(cast);
            for (int i = 0; i < tables.Functions.Count; i++) _functions.Add(tables.Functions[i].Text());
            for (int i = 0; i < tables.Getters.Count; i++) _getters.Add(tables.Getters[i].Text());
            Casts();
        }

        public CastMakers Cast => _cast;

        /// <summary>SCENARIOS' keys, in the module's order.</summary>
        public List<string> Keys()
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in _d["SCENARIOS"].Members) keys.Add(member.Key); // js-for-of (a table's object)
            return keys;
        }

        // ---- The levels' code (Scenarios.Casts.cs registers each) ------------------------------------------------------------------------

        private readonly OrderedMap<string, Func<Rng, CastSides>> _levelCasts = new OrderedMap<string, Func<Rng, CastSides>>();
        private readonly OrderedMap<string, Func<Rng, CastSides, CastSides>> _wingsCasts = new OrderedMap<string, Func<Rng, CastSides, CastSides>>();

        /// <summary>
        /// SCENARIOS[key].cast, wrapped as the module's last loop wraps it (:2759: `owner.cast = (...args) => pinNamedSides(cast(...args))`).
        /// Null where the level has none; throws where it has one not ported.
        /// </summary>
        private Func<Rng, CastSides> LevelCast(string key)
        {
            if (!_functions.Contains("SCENARIOS." + key + ".cast")) return null;
            if (!_levelCasts.TryGetValue(key, out Func<Rng, CastSides> cast)) throw new NotPortedException("scenarios.js SCENARIOS." + key + ".cast (B6a: this level's cast is not ported yet)");
            return random => _cast.PinNamedSides(cast(random));
        }

        /// <summary>SCENARIOS[key].wings.cast, wrapped as LevelCast's.</summary>
        private Func<Rng, CastSides, CastSides> WingsCast(string key)
        {
            if (!_functions.Contains("SCENARIOS." + key + ".wings.cast")) return null;
            if (!_wingsCasts.TryGetValue(key, out Func<Rng, CastSides, CastSides> cast)) throw new NotPortedException("scenarios.js SCENARIOS." + key + ".wings.cast (B6a: this level's wings are not ported yet)");
            return (random, sides) => _cast.PinNamedSides(cast(random, sides));
        }

        /// <summary>Any other code a level holds (a story's, a stage's): not ported here, thrown by its path.</summary>
        private void NoOtherCode(string key)
        {
            string head = "SCENARIOS." + key + ".";
            foreach (string path in _functions) // js-for-of (the generator's list)
            {
                if (!path.StartsWith(head, StringComparison.Ordinal)) continue;
                if (path == head + "cast" || path == head + "wings.cast") continue;
                throw new NotPortedException("scenarios.js " + path + " (B6a: a level's code not ported)");
            }
        }

        // ---- scenarios.js:953 battleOf ---------------------------------------------------------------------------------------------------

        /// <summary>scenarios.js:953 battleOf(key, { themes }): the level with its wings joined, drawn apart, each side in its army's colours.</summary>
        public ScenarioLevel BattleOf(string key, bool themes = true)
        {
            DataNode node = _d["SCENARIOS"];
            if (!node.Has(key)) throw new ArgumentException("scenarios.js SCENARIOS has no level " + key);
            NoOtherCode(key);
            LevelPlain scenario = LevelPlain.From(node[key]);
            Func<Rng, CastSides> scenarioCast = LevelCast(key);
            var level0 = new ScenarioLevel { Key = key, Data = scenario, Cast = scenarioCast, Source = scenario };
            LevelPlain wings = scenario["wings"];
            ScenarioLevel level;
            if (!wings.IsNullish)
            {
                Func<Rng, CastSides, CastSides> wingsCast = WingsCast(key);
                LevelPlain camera = wings["camera"].IsNullish ? scenario["camera"] : wings["camera"];
                var formation = LevelPlain.Object(("red", LevelPlain.Spread(scenario["formation"]["red"], wings["formation"]["red"])), ("blue", LevelPlain.Spread(scenario["formation"]["blue"], wings["formation"]["blue"])));
                LevelPlain joined = wings["zones"].Truthy
                    ? scenario.With(("arena", wings["arena"]), ("camera", camera), ("zones", wings["zones"]), ("formation", formation))
                    : scenario.With(("arena", wings["arena"]), ("camera", camera), ("formation", formation));
                level = DrawnApart(level0.With(joined, random => wingsCast(random, scenarioCast(random))));
            }
            else level = DrawnApart(level0);
            // Each side in its army's colours (armythemes.js: colour only), unless asked without (the themes' test).
            if (!themes || level.Cast == null) return level;
            // And under its army's flag (ArmyFlags; Unity's own).
            Func<Rng, CastSides> cast = level.Cast;
            string ArmyOf(string corner) => scenario["armies"].Truthy && scenario["armies"][corner].Count > 0 ? scenario["armies"][corner][0].Text() : null;
            ArmyFlag red = _themes.Flags.OfBattle(key, "red", ArmyOf("red")), blue = _themes.Flags.OfBattle(key, "blue", ArmyOf("blue"));
            LevelPlain sides = _themes.BattleThemes(key, scenario["armies"]);
            if (sides == null) return red == null && blue == null ? level : level.With(level.Data, random => _themes.Flagged(cast(random), red, blue));
            ScenarioLevel themed = level.With(level.Data.With(("themes", sides)), random => _themes.Flagged(_themes.ThemedSides(cast(random), sides), red, blue));
            themed.Themes = sides;
            return themed;
        }

        // ---- What createWorld takes of the level by reference (scenarios.js:2790 `arena: scenario.arena, rules: scenario.rules`) -----------

        /// <summary>
        /// The level's floor as createWorld takes it: the level's own Arena (the Tables', PackModules.cs) where battleOf left its arena as it
        /// is (a duel; an ambush: drawnApart :1021-1024), else a new Arena of the drawn-apart keys (:1036 `{ ...level.arena, halfX }`) holding
        /// the level's own works. Null where the level has none.
        /// </summary>
        public Arena ArenaOf(ScenarioLevel level)
        {
            LevelPlain plain = level.Arena;
            if (plain.IsUndefined) return null;
            // P-WIRE: a level fought on a baked floor (BakedFloors) takes its floor from the baked place, where the floor is of the size the level is
            // fought at; a level of another size (a mustered army's wider floor) keeps its generated tables.
            // The level's own works (walls, stakes, ditches, breach, placeDraws) it lays on the baked floor (BakedFloors.ArenaOf, BAKED-PLACE.md section 9).
            LevelPlain source = level.Source["arena"];
            object own = _own.TryGetValue(level.Key, out ScenarioObjects objects) ? objects.Arena : null;
            if (_baked != null && _baked.Has(level.Key) && _baked.FitsLevel(level.Key, plain["halfX"].Number(), plain["halfZ"].Number()))
            {
                Works laid = null;
                if (plain.Has("works"))
                {
                    if (!ReferenceEquals(plain["works"], source["works"]) || !(own is Arena owned) || owned.Works == null)
                        throw new NotPortedException("scenarios.js SCENARIOS." + level.Key + ": a floor's works that are not the level's own arena's (a wings' floor's; the pack holds no wings)");
                    laid = owned.Works;
                }
                return _baked.ArenaOf(level.Key, plain["halfX"].Number(), plain["halfZ"].Number(), _t.Config, laid);
            }
            if (ReferenceEquals(plain, source) && own is Arena same) return same;
            Works works = null;
            if (plain.Has("works"))
            {
                if (!ReferenceEquals(plain["works"], source["works"]) || !(own is Arena table) || table.Works == null)
                    throw new NotPortedException("scenarios.js SCENARIOS." + level.Key + ": a floor's works that are not the level's own arena's (a wings' floor's; the pack holds no wings)");
                works = table.Works;
            }
            Arena arena = LevelWorld.ArenaOf(plain, level.Key, works);
            // A floor whose `terrain` is a place's getter (ScenariosTables.Getters: SCENARIOS.pyongyang's arena, :2521, and its wings', :2529,
            // both pyongyangTownTerrain()): `{ ...level.arena, halfX }` (:1036) called it, so the copy holds its value after halfX and halfZ,
            // the place's one object (PlacesPack.FloorOf). Tables loaded without the places hold none: thrown, never a floor without it.
            string getter = "SCENARIOS." + level.Key + (level.Source["wings"].IsNullish ? "" : ".wings") + ".arena.terrain";
            if (arena != null && _getters.Contains(getter))
            {
                arena.Terrain = PlacesPack.FloorOf(_t, level.Key)
                    ?? throw new NotPortedException("scenarios.js " + getter + ": the Tables hold no places (PlacesPack.LoadTables; HacsPack registers them once B3-T's lands, needs/b7.md 1)");
                arena.JsSet("terrain");
            }
            return arena;
        }

        /// <summary>The level's rules as createWorld takes them: its own Rules (the Tables') where battleOf kept them (`{ ...scenario }`); null where none.</summary>
        public Rules RulesOf(ScenarioLevel level)
        {
            LevelPlain plain = level.Rules;
            if (ReferenceEquals(plain, level.Source["rules"]) && _own.TryGetValue(level.Key, out ScenarioObjects objects) && objects.Rules is Rules same) return same;
            return LevelWorld.RulesOf(plain, level.Key);
        }

        // ---- scenarios.js:1007-1037 ------------------------------------------------------------------------------------------------------

        private DataNode Spread => _d["SPREAD"];

        /// <summary>SPREAD.room[scene], null where the scene has none.</summary>
        private DataNode RoomOf(string scene) => scene != null && Spread["room"].Has(scene) ? Spread["room"][scene] : null;

        /// <summary>scenarios.js:1007 spreadScale(fronts, factor, least).</summary>
        private static double SpreadScale(double red, double blue, double factor, double least)
        {
            double gap = red + blue;
            return gap > 0 ? Js.Max(factor, least / gap) : factor;
        }

        /// <summary>scenarios.js:1013 apartScale(fronts, { spread, scene, arena }).</summary>
        private double ApartScale(double red, double blue, ScenarioLevel level)
        {
            DataNode room = RoomOf(level.Scene);
            double? spread = level.Data["spread"].NumberOrNull;
            double before = SpreadScale(red, blue, spread ?? Spread["before"]["factor"].Number(), Spread["before"]["least"].Number());
            double fit = room != null ? 1 + (room["halfX"].Number() - level.Arena["halfX"].Number()) / Js.Max(Js.Max(1e-6, red), blue) : double.PositiveInfinity;
            return Js.Max(before, Js.Min(SpreadScale(red, blue, spread ?? Spread["factor"].Number(), Spread["least"].Number()), fit));
        }

        /// <summary>scenarios.js:1021 drawnApart(level): a battle with its armies drawn apart (SPREAD).</summary>
        public ScenarioLevel DrawnApart(ScenarioLevel level)
        {
            LevelPlain given = level.Formation;
            if (level.Cast == null || !given.Truthy) return level;
            // An ambush (a side's `ambush`: Cajamarca) is laid where it was laid: its men are not in lines to draw apart.
            if (given["red"]["ambush"].Truthy || given["blue"]["ambush"].Truthy) return level;
            double red = given["red"]["front"].NumberOrNull ?? 0;
            double blue = given["blue"]["front"].NumberOrNull ?? 0;
            DataNode room = RoomOf(level.Scene);
            double scale = ApartScale(red, blue, level);
            LevelPlain Side(string corner, double front) => given[corner]["front"].IsUndefined ? given[corner] : given[corner].With(("front", LevelPlain.Of(front * scale)));
            LevelPlain formation = LevelPlain.Object(("red", Side("red", red)), ("blue", Side("blue", blue)));
            double back = Js.Max(red * (scale - 1), blue * (scale - 1));
            double halfX = Js.Min(room != null ? room["halfX"].Number() : double.PositiveInfinity, level.Arena["halfX"].Number() + back);
            double grown = halfX / level.Arena["halfX"].Number();
            LevelPlain camera = level.Data["camera"];
            if (camera.Truthy)
            {
                double roomCamera = room != null && room.Has("camera") ? room["camera"].Number() : double.PositiveInfinity;
                camera = camera["maxDistance"].IsUndefined
                    ? camera.With(("distance", LevelPlain.Of(Js.Min(roomCamera, camera["distance"].Number() * grown))))
                    : camera.With(("distance", LevelPlain.Of(Js.Min(roomCamera, camera["distance"].Number() * grown))), ("maxDistance", LevelPlain.Of(Js.Min(roomCamera, camera["maxDistance"].Number() * grown))));
            }
            return level.With(level.Data.With(("arena", level.Arena.With(("halfX", LevelPlain.Of(halfX)))), ("camera", camera), ("formation", formation)), level.Cast);
        }

        // ---- scenarios.js:2767 scenarioFighters ----------------------------------------------------------------------------------------

        /// <summary>scenarios.js:2767 scenarioFighters(scenario): a duel's fighters, each body fed to its stated weight (or fat).</summary>
        public List<(BodyInputs Inputs, string Corner)> ScenarioFighters(ScenarioLevel scenario)
        {
            var fighters = new List<(BodyInputs, string)>();
            LevelPlain entries = scenario.Data["fighters"];
            for (int index = 0; index < entries.Count; index++)
            {
                LevelPlain entry = entries[index];
                double? weightKg = entry["weightKg"].NumberOrNull;
                double? bodyFat = entry["bodyFat"].NumberOrNull;
                // `const { weightKg, bodyFat, ...rest } = entry`
                var rest = new List<(string, LevelPlain)>();
                for (int k = 0; k < entry.Keys.Count; k++)
                {
                    string key = entry.Keys[k];
                    if (key != "weightKg" && key != "bodyFat") rest.Add((key, entry[key]));
                }
                string path = "SCENARIOS." + scenario.Key + ".fighters[" + index + "]";
                BodyInputs raw = BodyInputs.Read(Data.ParseJson(LevelPlain.Object(rest.ToArray()).Json(), path), new TableLinks());
                // (The spread keeps the man's outfit and accessories: the level's own objects, the Tables', PackModules.cs.)
                ScenarioFighterObjects own = _own.TryGetValue(scenario.Key, out ScenarioObjects objects) && objects.Fighters != null && index < objects.Fighters.Count ? objects.Fighters[index] : null;
                if (own?.Outfit != null && entry.Has("outfit")) raw = BodyInputs.JsWith(raw, ("outfit", own.Outfit));
                if (own?.Accessories != null && entry.Has("accessories")) raw = BodyInputs.JsWith(raw, ("accessories", own.Accessories));
                BodyInputs inputs = Bodies.NormaliseInputs(_t, raw);
                double lean = (JsObj.At(_t.Body.Frames, inputs.Frame) ?? _t.Body.Frames["medium"]).Lean;
                inputs.Calories = Js.Round(bodyFat.HasValue && bodyFat.Value != 0 && !double.IsNaN(bodyFat.Value)
                    ? Physiology.CaloriesForBodyFat(_t, inputs, bodyFat.Value, lean)
                    : Physiology.CaloriesForWeight(_t, inputs, weightKg ?? double.NaN, lean));
                inputs.SetKey("calories");
                fighters.Add((inputs, index == 0 ? "red" : "blue"));
            }
            return fighters;
        }

        // ---- scenarios.js:224 company ----------------------------------------------------------------------------------------------------

        /// <summary>scenarios.js:224 company(styles, make): `count` men of each style, in the styles' order.</summary>
        private static List<BodyInputs> Company(DataNode styles, Func<string, BodyInputs> make)
        {
            var men = new List<BodyInputs>();
            foreach (KeyValuePair<string, DataNode> member in styles.Members) // js-for-of (Object.entries of a table's object)
                for (int index = 0; index < member.Value.Number(); index += 1) men.Add(make(member.Key));
            return men;
        }

        /// <summary>scenarios.js:30 total(styles).</summary>
        private static double Total(DataNode styles)
        {
            double sum = 0;
            foreach (KeyValuePair<string, DataNode> member in styles.Members) sum += member.Value.Number(); // js-for-of
            return sum;
        }

        private static List<BodyInputs> Slice(List<BodyInputs> men, int start, int end)
        {
            var sliced = new List<BodyInputs>();
            for (int i = start; i < end && i < men.Count; i++) sliced.Add(men[i]);
            return sliced;
        }

        private static List<BodyInputs> Concat(List<BodyInputs> a, List<BodyInputs> b)
        {
            var joined = new List<BodyInputs>(a);
            joined.AddRange(b);
            return joined;
        }
    }
}
