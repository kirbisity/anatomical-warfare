// Slice B6d: test/custombattle.test.js (515af919) ported, each test under its own name with its cases, assertions and tolerances. A battle is
// plain data (LevelPlain), weighed as deepEqual weighs it (Deep: keys sorted, undefined written, -0 apart from 0; a man's inputs held as an
// object by RandomArmyTests.Man). What the port cannot make yet is named, never passed; the canal town's ground and Pyongyang's walls
// are both made; each test asserts what it can first. A faction whose men carry `doctrine` (Kirbisity's
// Order) and a man saved with `saved` are made since B-CEN (BodyInputs declares both keys).
using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class CustomBattleTests
    {
        private static SetupsKit.Kit K => SetupsKit.Get();
        private static CustomBattles C => K.Custom;
        private static DataNode First => C.C["first"];

        // ---- Plain data ----

        private static LevelPlain S(string s) => LevelPlain.Of(s);
        private static LevelPlain N(double n) => LevelPlain.Of(n);
        private static LevelPlain O(params (string, LevelPlain)[] entries) => LevelPlain.Object(entries);
        private static LevelPlain A(params LevelPlain[] items) => LevelPlain.Array(new List<LevelPlain>(items));

        /// <summary>`men(unit, count, at)`: `count` men of `unit` at `at` ([0, 0] by default).</summary>
        private static List<LevelPlain> Men(string unit, int count, double x = 0, double z = 0)
        {
            var men = new List<LevelPlain>();
            for (int i = 0; i < count; i++) men.Add(O(("unit", S(unit)), ("at", A(N(x), N(z)))));
            return men;
        }

        private static LevelPlain List(params List<LevelPlain>[] parts)
        {
            var all = new List<LevelPlain>();
            for (int i = 0; i < parts.Length; i++) all.AddRange(parts[i]);
            return LevelPlain.Array(all);
        }

        /// <summary>`{ map, factions: { red, blue }, sides: { red: { men }, blue: { men } } }` (and more keys after).</summary>
        private static LevelPlain Battle(string map, string red, string blue, LevelPlain redMen, LevelPlain blueMen, params (string, LevelPlain)[] more)
        {
            var entries = new List<(string, LevelPlain)> { ("map", S(map)), ("factions", O(("red", S(red)), ("blue", S(blue)))), ("sides", O(("red", O(("men", redMen))), ("blue", O(("men", blueMen))))) };
            entries.AddRange(more);
            return O(entries.ToArray());
        }

        /// <summary>A value as deepEqual weighs it.</summary>
        internal static string Deep(LevelPlain v)
        {
            var sb = new StringBuilder();
            Write(sb, v);
            return sb.ToString();
        }

        private static void Write(StringBuilder sb, LevelPlain v)
        {
            switch (v.Kind)
            {
                case LevelPlain.Kinds.Undefined: sb.Append("undefined"); return;
                case LevelPlain.Kinds.Null: sb.Append("null"); return;
                case LevelPlain.Kinds.Bool: sb.Append(v.Bool() ? "true" : "false"); return;
                case LevelPlain.Kinds.Number: sb.Append(SetupsRollTests.Num(v.Number())); return;
                case LevelPlain.Kinds.String: sb.Append('"').Append(v.Text().Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"'); return;
                case LevelPlain.Kinds.Record: sb.Append("inputs").Append(RandomArmyTests.Man(v.Inputs)); return;
                case LevelPlain.Kinds.Array:
                    sb.Append('[');
                    for (int i = 0; i < v.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        Write(sb, v[i]);
                    }
                    sb.Append(']');
                    return;
                default:
                    var keys = new List<string>(v.Keys);
                    Js.StableSort(keys, string.CompareOrdinal);
                    sb.Append('{');
                    for (int i = 0; i < keys.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        sb.Append(keys[i]).Append(':');
                        Write(sb, v[keys[i]]);
                    }
                    sb.Append('}');
                    return;
            }
        }

        private static double[] At(LevelPlain at) => new[] { at[0].NumberOrNull ?? double.NaN, at[1].NumberOrNull ?? double.NaN };

        private static int FindIndex(LevelPlain list, Func<LevelPlain, bool> test)
        {
            for (int i = 0; i < list.Count; i++) if (test(list[i])) return i;
            return -1;
        }

        private static bool Every(LevelPlain list, Func<LevelPlain, bool> test)
        {
            for (int i = 0; i < list.Count; i++) if (!test(list[i])) return false;
            return true;
        }

        /// <summary>`{ ...battle, sides: { ...battle.sides, [corner]: side } }`.</summary>
        private static LevelPlain WithSide(LevelPlain battle, string corner, LevelPlain side) => battle.With(("sides", battle["sides"].With((corner, side))));

        private static OrderedMap<string, string> Factions(string corner, string faction) => new OrderedMap<string, string> { [corner] = faction };

        /// <summary>`WARRIORS.find((warrior) => warrior.faction === faction)`.</summary>
        private static RosterCard FirstWarriorOf(string faction)
        {
            for (int i = 0; i < K.Roster.Warriors.Count; i++) if (K.Roster.Warriors[i].Faction == faction) return K.Roster.Warriors[i];
            return null;
        }

        private sealed class MemoryStorage : ICustomStorage
        {
            public readonly OrderedMap<string, string> Kept = new OrderedMap<string, string>();
            public string GetItem(string key) => Kept.TryGetValue(key, out string value) ? value : null;
            public void SetItem(string key, string value) => Kept[key] = value;
        }

        private sealed class BrokenStorage : ICustomStorage
        {
            public string GetItem(string key) => throw new InvalidOperationException("blocked");
            public void SetItem(string key, string value) => throw new InvalidOperationException("blocked");
        }

        private static void Done(List<string> parked)
        {
            if (parked.Count > 0) Assert.Inconclusive("all else held; not made by the port yet: " + string.Join("; ", parked));
        }

        private static bool Mounted(BodyInputs inputs) => HorsesFns.IsMounted(K.T, K.Memo, inputs);

        // ---- The tests ----

        [Test]
        public void EveryFactionOfferedHasFighters_AndEachOfItsUnitsMakesAManOfItself_OnFootAndOnHorseForAnyMan()
        {
            var parked = new List<string>();
            List<CustomFaction> factions = C.CustomFactions();
            Assert.That(factions.Count >= 10, string.Join(",", factions.ConvertAll(faction => faction.Key)));
            var unitsOf = new OrderedMap<string, List<SetupUnit>>();
            for (int f = 0; f < factions.Count; f++)
            {
                string key = factions[f].Key;
                List<SetupUnit> units = C.CustomUnitsOf(key);
                unitsOf[key] = units;
                Assert.That(units.Count, Is.GreaterThan(0), key);
                var ids = new OrderedSet<string>();
                for (int i = 0; i < units.Count; i++) ids.Add(units[i].Id);
                Assert.That(ids.Count, Is.EqualTo(units.Count), key + ": unit ids are unique");
                for (int i = 0; i < units.Count; i++)
                {
                    SetupUnit unit = units[i];
                    BodyInputs man;
                    try
                    {
                        man = unit.MakeAt(0);
                    }
                    catch (NotPortedException e)
                    {
                        parked.Add(key + ": " + unit.Id + " (" + e.Message + ")");
                        continue;
                    }
                    Assert.That(K.Muster.UnitOf(units, man)?.Id, Is.EqualTo(unit.Id), key + ": " + unit.Id + " is known again");
                    Assert.That(Mounted(man), Is.EqualTo(unit.Mounted), key + ": " + unit.Id + " rides as it says");
                    if (unit.Mounted) Assert.That(HorsesFns.CanRide(K.T, K.Memo, man), key + ": " + unit.Id + " rides a horse his kit has");
                }
            }
            // Every fighter of the roster is offered by a faction (factions.js), in its look where it gives him one.
            // (Each faction's units made once here: customUnitsOf is the same for the same key.)
            for (int w = 0; w < K.Roster.Warriors.Count; w++)
            {
                RosterCard warrior = K.Roster.Warriors[w];
                bool offered = false;
                for (int f = 0; f < factions.Count && !offered; f++)
                    offered = unitsOf[factions[f].Key].Exists(unit => unit.Warrior != null && unit.Warrior.Split('@')[0] == warrior.Key);
                Assert.That(offered, warrior.Key);
            }
            // The knight is one unit in each European faction's look, each a unit of its own there.
            foreach ((string faction, string look) in new[] { ("england", "plate@england"), ("france", "plate@france"), ("empire", "plate@empire") }) // js-for-of (a literal)
                Assert.That(C.CustomUnitsOf(faction).Exists(unit => unit.Warrior == look), look);
            // Any man may be put on a horse (2026-11-13, the user's call), the Mexica on the Spaniards' kind; beasts and machines not.
            Assert.That(C.CustomUnitsOf("mexica").Exists(unit => unit.Mounted));
            Assert.That(C.CustomUnitsOf("primates").TrueForAll(unit => !unit.Mounted));
            Done(parked);
        }

        [Test]
        public void ADryDayIsTheGroundAsItWas_AndRainIsTheSimulationsRainRule()
        {
            // (Unity's own, 12-25: the meadow, Agincourt, the coastal fort and Canton have a dry day and a rain; the canal town's Showers set the rule too)
            foreach (string map in CustomBattles.DryOrRain)
            {
                LevelPlain Fought(params (string, LevelPlain)[] more) =>
                    Battle(map, "romans", "steppe", List(Men("legionary", 6, -8, 1)), List(Men("steppeArcher.horse", 4, 9, -2)), more);
                Assert.That(C.CustomWeathersOf(map).ConvertAll(w => w["key"].Text()), Is.EqualTo(new[] { "dry", "rain" }), map);
                // (the battle as it was fought before the ground had weathers: no weather in it. Dry, and the settled default, make the very same level)
                string before = Deep(C.CustomLevelOf(Fought()).Level.Data);
                // (dry says its name, which the picture reads and the simulation does not; nothing else differs)
                LevelPlain was = C.CustomLevelOf(Fought()).Level.Data, now = C.CustomLevelOf(Fought(("weather", S("dry")))).Level.Data;
                Assert.That(now.Keys.Count, Is.EqualTo(was.Keys.Count + 1), map + ": one key more, its weather's name");
                foreach (string key in was.Keys) Assert.That(Deep(now[key]), Is.EqualTo(Deep(was[key])), map + ": dry is the level it was, " + key);
                Assert.That(before, Is.Not.Empty);
                LevelPlain settled = C.SettleBattle(Fought());
                Assert.That(settled["weather"].Text(), Is.EqualTo("dry"), map + ": dry the default");
                ScenarioLevel dry = C.CustomLevelOf(settled).Level;
                Assert.That(dry.Data.Has("rules"), Is.False, map);
                Assert.That(dry.Data["weather"]["town"]["name"].Text(), Is.EqualTo("dry"), map);
                ScenarioLevel rain = C.CustomLevelOf(C.SettleBattle(Fought(("weather", S("rain"))))).Level;
                Assert.That(rain.Data["weather"]["town"]["name"].Text(), Is.EqualTo("rain"), map);
                Assert.That(LevelWorld.RulesOf(rain.Rules, rain.Key).Rain, Is.True, map + ": the rule a matchlock's misfire reads (Ranged: world.Rules.Rain)");
            }
            LevelPlain Town(string weather) => C.SettleBattle(Battle("canaltown", "romans", "steppe", List(Men("legionary", 6, -8, 1)), List(Men("steppeArcher.horse", 4, 9, -2)), ("weather", S(weather))));
            Assert.That(LevelWorld.RulesOf(C.CustomLevelOf(Town("rain")).Level.Rules, "custom").Rain, Is.True, "the canal town's Showers");
            foreach (string weather in new[] { "damp", "dry" }) Assert.That(C.CustomLevelOf(Town(weather)).Level.Data.Has("rules"), Is.False, weather);
            Assert.That(C.CustomWeathersOf("sengoku"), Is.Empty, "a ground not named has none, as before");
        }

        [Test]
        public void ACustomBattleIsALevelOnItsChosenGround_ItsFloorItsUnitsTheCaps_EachManWhereHeWasPut()
        {
            LevelPlain battle = C.SettleBattle(Battle("sengoku", "romans", "steppe", List(Men("legionary", 6, -8, 1)), List(Men("steppeArcher.horse", 4, 9, -2))));
            CustomLevel level = C.CustomLevelOf(battle);
            Assert.That(level.Level.Data["scene"].Text(), Is.EqualTo("sengoku"));
            Assert.That(Deep(level.Level.Data["arena"]), Is.EqualTo(Deep(LevelPlain.From(C.C["maps"]["sengoku"]["arena"]))));
            Assert.That(Deep(level.Level.Data["caps"]), Is.EqualTo(Deep(O(("side", N(500)), ("total", N(500))))), "the valley holds the whole 500");
            Assert.That(Deep(level.Level.Data["sideNames"]), Is.EqualTo(Deep(O(("red", S("Rome")), ("blue", S("Mongols"))))), "the old steppe key the Mongols now");
            CastSides cast = level.Cast();
            Assert.That(cast["red"].Count, Is.EqualTo(6));
            Assert.That(cast["blue"].Count, Is.EqualTo(4));
            Assert.That(cast["blue"].TrueForAll(Mounted), "the horse archers ride");
            Assert.That(Deep(level.Level.Data["places"]["red"][0]), Is.EqualTo(Deep(A(N(-8), N(1)))));
        }

        [Test]
        public void ACustomBattleIsFoughtFromItsSetup_EveryManWhereHeWasPut_TheRidersOnTheirHorses()
        {
            LevelPlain battle = C.SettleBattle(Battle("field", "knights", "japanese", List(Men("plate", 3, -6, 0), new List<LevelPlain> { O(("unit", S("plate.horse")), ("at", A(N(-12), N(8)))) }), List(Men("ashigaruSpear", 4, 7, -3))));
            MusterSetup setup = C.CustomSetup(battle);
            ScenarioLevel level = K.Muster.MusterLevel(C.CustomLevelOf(setup.Battle).Level, setup);
            CastSides cast = level.Cast(null);
            var entries = new List<WorldEntry>();
            foreach (string corner in new[] { "red", "blue" }) // js-for-of (a literal)
                for (int i = 0; i < cast[corner].Count; i++) entries.Add(new WorldEntry { Inputs = Bodies.NormaliseInputs(K.T, BodyInputsClone.Of(cast[corner][i])), Corner = corner });
            WorldOptions options = WorldContent.Load(K.T).Given(new WorldOptions { Seed = 2, Arena = LevelWorld.ArenaOf(level.Data["arena"], K.Custom.Key), Formation = LevelWorld.FormationOf(level.Data["formation"], K.Custom.Key)?.Orders });
            World world = Engine.Sim.CreateWorld(K.T, entries, options);
            Assert.That(world.Fighters.Count, Is.EqualTo(8));
            Fighter rider = world.Fighters.Find(fighter => fighter.Corner == "red" && fighter.Mount != null);
            Assert.That(rider, Is.Not.Null, "the knight on horse rides");
            foreach (Fighter fighter in world.Fighters) // js-for-of
            {
                double[] at = { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };
                double[] wanted = fighter.Mount != null ? new double[] { -12, 8 } : fighter.Corner == "red" ? new double[] { -6, 0 } : new double[] { 7, -3 };
                Assert.That(JsMath.Hypot(at[0] - wanted[0], at[1] - wanted[1]) < 1.5, fighter.Corner + " at " + Js.ToFixed(at[0], 1) + "," + Js.ToFixed(at[1], 1) + ", put at " + wanted[0] + "," + wanted[1]);
            }
        }

        [Test]
        public void ABattleIsKeptInsideItsBounds_TheCapsASideAndInAll_KnownGroundAndUnits_EveryManOnHisSidesGround()
        {
            var parked = new List<string>();
            LevelPlain big = C.SettleBattle(Battle("nowhere", "knights", "atlantis", List(Men("plate", 60, -5, 0), Men("ghost", 3)), List(Men("oyoroi", 40, 5, 0))));
            Assert.That(big["map"].Text(), Is.EqualTo(First["map"].Text()));
            Assert.That(big["factions"]["blue"].Text(), Is.EqualTo(First["factions"]["blue"].Text()));
            Assert.That(big["sides"]["red"]["men"].Count + big["sides"]["blue"]["men"].Count, Is.EqualTo(100), "the first ground holds them all (no ghosts among the knights)");
            // A small ground: a side no more than its zone holds, both together no more than twice that.
            LevelPlain crowded = C.SettleBattle(Battle("port", "knights", "japanese", List(Men("plate", 100, -5, 0)), List(Men("oyoroi", 90, 5, 0))));
            (double side, double total) = C.GroundCaps(C.CustomLevelOf(crowded).Level);
            Assert.That(side < 100 && side >= C.C["least"]["side"].Number(), "the harbour: " + side + " a side");
            Assert.That((double)crowded["sides"]["red"]["men"].Count, Is.EqualTo(side));
            Assert.That((double)(crowded["sides"]["red"]["men"].Count + crowded["sides"]["blue"]["men"].Count), Is.EqualTo(Js.Min(total, side + 90)));
            // Never under the caps every ground had before.
            List<string> maps = C.MapKeys();
            for (int i = 0; i < maps.Count; i++)
            {
                CustomLevel level;
                try
                {
                    level = C.CustomLevelOf(C.SettleBattle(O(("map", S(maps[i])), ("factions", LevelPlain.From(First["factions"])), ("sides", O(("red", O(("men", A()))), ("blue", O(("men", A()))))))));
                }
                catch (NotPortedException e)
                {
                    parked.Add(maps[i] + " (" + e.Message + ")");
                    continue;
                }
                // (but where they cannot stand a body's width apart)
                double stand = Math.Min(Muster.Standing(K.Muster.ZoneOf(level.Level, "red")), Muster.Standing(K.Muster.ZoneOf(level.Level, "blue")));
                Assert.That(level.SideCap >= Math.Min(stand, C.C["least"]["side"].Number()) && level.TotalCap >= Math.Min(2 * stand, C.C["least"]["total"].Number()) && level.TotalCap <= 500, maps[i] + ": " + Deep(level.Level.Data["caps"]));
            }
            // (An old battle's `plate`, the knight's own unit, is England's look of him now: factions.js.)
            Assert.That(Every(big["sides"]["red"]["men"], man => man["unit"].Text() == "plate@england"), "no unit the faction has not");
            // A man put on the enemy's ground is brought back onto his own.
            LevelPlain strayed = C.SettleBattle(Battle("town", "knights", "japanese", List(Men("plate", 1, 40, 30)), List(Men("oyoroi", 1, -40, 0)), ("lead", O(("corner", S("blue")), ("index", N(5))))));
            ScenarioLevel own = C.CustomLevelOf(strayed).Level;
            Assert.That(K.Muster.InZone(own, "red", At(strayed["sides"]["red"]["men"][0]["at"])));
            Assert.That(K.Muster.InZone(own, "blue", At(strayed["sides"]["blue"]["men"][0]["at"])));
            Assert.That(strayed["lead"].IsNull, "a man played who is not there is nobody");
            // The setup screen's room under the caps: a side's, then both together's.
            var least = new ScenarioLevel { Key = "roomFor", Data = O(("caps", LevelPlain.From(C.C["least"]))) };
            var set = new ScenarioLevel { Key = "roomFor", Data = O() };
            Assert.That(K.Muster.RoomFor(least, 50, 0, "red", 5), Is.EqualTo(2));
            Assert.That(K.Muster.RoomFor(least, 40, 28, "blue", 5), Is.EqualTo(2));
            Assert.That(K.Muster.RoomFor(set, 10, 50, "red", 5), Is.EqualTo(5), "a set battle: MUSTER.cap a side, no cap in all");
            Assert.That(K.Muster.RoomFor(set, K.Muster.M["cap"].Number(), 0, "red", 1), Is.EqualTo(0));
            Done(parked);
        }

        [Test]
        public void TheLastCustomBattleIsKeptAndComesBackAsItWas_AStorageThatWillNotKeepIt_OrAGarbledMemory_StartsAfresh()
        {
            var storage = new MemoryStorage();
            string firstBattle = Deep(C.FirstBattle());
            Assert.That(Deep(C.ReadCustomBattle(storage)), Is.EqualTo(firstBattle), "a first visit");
            LevelPlain battle = C.SettleBattle(O(("map", S("cajamarca")), ("factions", O(("red", S("ottomans")), ("blue", S("chinese")))),
                ("sides", O(("red", O(("men", List(Men("janissary", 5, -5, 2))), ("formation", S("wedge")))), ("blue", O(("men", List(Men("mingSpear", 7, 6, -1))), ("formation", S("hand")))))),
                ("lead", O(("corner", S("blue")), ("index", N(2))))));
            Assert.That(C.WriteCustomBattle(battle, storage));
            Assert.That(Deep(C.ReadCustomBattle(storage)), Is.EqualTo(Deep(battle)));
            storage.SetItem(C.C["storageKey"].Text(), "{not json");
            Assert.That(Deep(C.ReadCustomBattle(storage)), Is.EqualTo(firstBattle));
            Assert.That(C.WriteCustomBattle(battle, new BrokenStorage()), Is.False);
            Assert.That(Deep(C.ReadCustomBattle(new BrokenStorage())), Is.EqualTo(firstBattle));
            Assert.That(Deep(C.ReadCustomBattle(null)), Is.EqualTo(firstBattle));
        }

        [Test]
        public void AFirstVisitHasMenOnBothSides_ANewFactionStartsItsSideAfresh_NewGroundDrawsBothSidesUpOnIt()
        {
            LevelPlain first = C.FirstBattle();
            Assert.That(first["sides"]["red"]["men"].Count > 0 && first["sides"]["blue"]["men"].Count > 0);
            LevelPlain changed = C.ChangeBattle(first, factions: Factions("blue", "gladiators"));
            Assert.That(Deep(changed["sides"]["red"]), Is.EqualTo(Deep(first["sides"]["red"])), "the side not changed is kept");
            List<SetupUnit> gladiators = C.CustomUnitsOf("gladiators");
            Assert.That(Every(changed["sides"]["blue"]["men"], man => gladiators.Exists(unit => unit.Id == man["unit"].Text())));
            LevelPlain moved = C.ChangeBattle(changed, map: S("port"));
            ScenarioLevel level = C.CustomLevelOf(moved).Level;
            foreach (string corner in new[] { "red", "blue" }) // js-for-of (a literal)
            {
                Assert.That(moved["sides"][corner]["men"].Count, Is.EqualTo(changed["sides"][corner]["men"].Count));
                Assert.That(Every(moved["sides"][corner]["men"], man => K.Muster.InZone(level, corner, At(man["at"]), 1e-9)), corner + " on the port's floor");
            }
        }

        [Test]
        public void TheWallsOfPyongyang_TheBattlesOwnWall_BothSidesDrawnUpBeforeIt_ThePlacesWeathersOffered_TheFirstByDefault()
        {
            // PYONGYANG_1593.wall (story/battles/03-pyongyang.js:61, B3-S2's: not ported here): its foot and height as the source holds them.
            const double wallX = 1, wallHeight = 4.5;
            // places/pyongyang.js PYONGYANG_WEATHER and pyongyangPlan(): B7's (PyongyangTables; the plan's `outside`, CustomBattles.Pyongyang's).
            DataNode pyongyangWeather = PyongyangTables.Load().Tables["PYONGYANG_WEATHER"];
            LevelPlain battle = C.ChangeBattle(C.FirstBattle(), map: S("pyongyang"));
            CustomLevel level = C.CustomLevelOf(battle);
            Works works = level.Level.Arena["works"].HeldWorks;
            List<double[]> walls = works.Walls[0].Points;
            Assert.That(walls[0][0], Is.EqualTo(wallX));
            Assert.That(works.Ditches[0].Profile[1][1], Is.EqualTo(wallHeight));
            // The ground under it is the place's own field, as the battle's is (feet land where the place draws it).
            Assert.That(works.Ground[0], Is.SameAs(C.Pyongyang.Outside()));
            Assert.That(works.PlaceDraws, Is.EqualTo(true));
            foreach (string corner in new[] { "red", "blue" }) // js-for-of (a literal)
            {
                LevelPlain men = battle["sides"][corner]["men"];
                for (int i = 0; i < men.Count; i++) Assert.That(At(men[i]["at"])[0] < wallX - 5, corner + " stands before the wall (" + men[i]["at"].Json() + ")");
            }
            List<DataNode> weathers = C.CustomWeathersOf("pyongyang");
            // (The night is the story's own, walked: not a weather of Battle Mode.)
            var offered = new List<string>();
            for (int i = 0; i < weathers.Count; i++) offered.Add(weathers[i]["key"].Text());
            offered.Sort(string.CompareOrdinal);
            var own = new List<string>();
            foreach (KeyValuePair<string, DataNode> weather in pyongyangWeather.Members) if (weather.Key != "night") own.Add(weather.Key); // js-for-of (Object.keys)
            own.Sort(string.CompareOrdinal);
            Assert.That(offered.Remove("heavysnow"), Is.True, "and Unity's own heavy snow");
            Assert.That(string.Join(",", offered), Is.EqualTo(string.Join(",", own)));
            Assert.That(battle["weather"].Text(), Is.EqualTo(weathers[0]["key"].Text()));
            Assert.That(level.Level.Data["weather"]["town"]["name"].Text(), Is.EqualTo("snow"));
            LevelPlain hazy = C.ChangeBattle(battle, weather: S("hazy"));
            Assert.That(C.CustomLevelOf(hazy).Level.Data["weather"]["town"]["name"].Text(), Is.EqualTo("hazy"));
            Assert.That(C.ChangeBattle(hazy, map: S("field"))["weather"].IsNull, Is.True, "a ground without weathers of its own has none");
            Assert.That(C.CustomLevelOf(C.ChangeBattle(hazy, map: S("field"))).Level.Data["weather"].IsUndefined, Is.True);
        }

        [Test]
        public void TheJiangnanCanalTown_TheWokouBattlesCourtOnThePlacesSquare_ItsWeathersOffered_TheFirstByDefault()
        {
            // places/canaltown.js CANAL_TOWN.court and CANAL_TOWN_WEATHER's keys, story/battles/02-wokou.js view.scene: as the source holds them
            // (written here: no Sim table carries the place's plan).
            const double courtHalfX = 18, courtHalfZ = 9;
            string[] townWeather = { "damp", "dry", "rain" };
            LevelPlain battle = C.ChangeBattle(C.FirstBattle(), map: S("canaltown"));
            CustomLevel level = C.CustomLevelOf(battle);
            // The same place and floor as the battle.
            Assert.That(level.Level.Data["scene"].Text(), Is.EqualTo("canaltown"));
            Assert.That(Deep(level.Level.Data["arena"]), Is.EqualTo(Deep(O(("halfX", N(courtHalfX)), ("halfZ", N(courtHalfZ))))));
            foreach (string corner in new[] { "red", "blue" }) // js-for-of (a literal)
            {
                LevelPlain men = battle["sides"][corner]["men"];
                Assert.That(men.Count > 0, corner + " has men");
                for (int i = 0; i < men.Count; i++)
                {
                    double[] at = At(men[i]["at"]);
                    Assert.That(Math.Abs(at[0]) <= courtHalfX && Math.Abs(at[1]) <= courtHalfZ, corner + " stands on the court (" + men[i]["at"].Json() + ")");
                }
            }
            List<DataNode> weathers = C.CustomWeathersOf("canaltown");
            var offered = new List<string>();
            for (int i = 0; i < weathers.Count; i++) offered.Add(weathers[i]["key"].Text());
            offered.Sort(string.CompareOrdinal);
            Assert.That(string.Join(",", offered), Is.EqualTo(string.Join(",", townWeather)));
            Assert.That(weathers[0]["key"].Text(), Is.EqualTo("damp"), "CANAL_TOWN_WEATHER's first");
            Assert.That(level.Level.Data["weather"]["town"]["name"].Text(), Is.EqualTo("damp"));
            Assert.That(C.CustomLevelOf(C.ChangeBattle(battle, weather: S("rain"))).Level.Data["weather"]["town"]["name"].Text(), Is.EqualTo("rain"));
            Assert.That(C.MapKeys(), Does.Contain("canaltown"));
            Assert.That(C.GroundOf("canaltown"), Is.SameAs(C.GroundOf("canaltown")), "made once (the getter's ??=)");
        }

        [Test]
        public void ASidesUnitsAreItsPeriodArmiesRanksFirst_ThenItsNamedFighters()
        {
            List<SetupUnit> units = C.CustomUnitsOf("japanese");
            int firstWarrior = units.FindIndex(unit => !string.IsNullOrEmpty(unit.Warrior));
            Assert.That(firstWarrior > 0 && units.GetRange(0, firstWarrior).TrueForAll(unit => !string.IsNullOrEmpty(unit.Army) && !string.IsNullOrEmpty(unit.Rank) && !string.IsNullOrEmpty(unit.Style)));
            Assert.That(units.GetRange(firstWarrior, units.Count - firstWarrior).TrueForAll(unit => !string.IsNullOrEmpty(unit.Warrior)));
            SetupUnit yari = units.Find(unit => unit.Id == "east.samurai.yari");
            Assert.That(yari.MakeAt(0).Style, Is.EqualTo("yari"));
            Assert.That(JsPlain.Sorted(yari.MakeAt(0).Look), Is.Not.EqualTo(JsPlain.Sorted(yari.MakeAt(1).Look)), "each man of a rank his own");
            Assert.That(RandomArmyTests.Man(yari.MakeAt(3)), Is.EqualTo(RandomArmyTests.Man(yari.MakeAt(3))));
        }

        [Test]
        public void AFirstVisit_ThePlayersSideARandomArmyUnderItsGeneralPlayed_TheEnemyGeneratedToCostAsMuch()
        {
            LevelPlain first = C.FirstBattle();
            LevelPlain red = first["sides"]["red"]["men"];
            Assert.That((double)red.Count, Is.EqualTo(First["men"].Number()));
            Assert.That(Deep(first["lead"]), Is.EqualTo(Deep(O(("corner", S("red")), ("index", N(FindIndex(red, man => man["leads"].Truthy)))))));
            int lead = (int)first["lead"]["index"].Number();
            Assert.That(red[lead]["unit"].Text(), Is.EqualTo("plate@england"), "the English Knight his side's general");
            LevelPlain blue = first["sides"]["blue"]["men"];
            int leaders = 0;
            for (int i = 0; i < blue.Count; i++) if (blue[i]["leads"].Truthy) leaders++;
            Assert.That(leaders, Is.EqualTo(1));
            string general = blue[FindIndex(blue, man => man["leads"].Truthy)]["unit"].Text();
            Assert.That(general == "nanban" || general == "odachi", general);
            CastSides cast = C.CustomLevelOf(first).Cast();
            Assert.That(cast["red"][lead].Leads != true, "the man played holds his own weapon, not the standard");
            Assert.That(cast["blue"].Exists(inputs => inputs.Leads == true), "the enemy's general leads it");
            // The men costed are the men fought: the enemy no dearer than the player's side, and short of it by less than a man.
            void Within(LevelPlain battle)
            {
                double own = C.SideCost(battle, "red"), enemy = C.SideCost(battle, "blue");
                double dearest = double.NegativeInfinity;
                List<BodyInputs> men = C.CustomLevelOf(battle).Cast()["blue"];
                for (int i = 0; i < men.Count; i++) dearest = Js.Max(dearest, K.Cost.ManCostOf(K.Memo, men[i]).Total);
                Assert.That(enemy <= own + 1e-9 && own - enemy < 1.5 * dearest, Js.ToFixed(own, 1) + " against " + Js.ToFixed(enemy, 1));
            }
            Within(first);
            Assert.That(first["sides"]["blue"]["generated"].Truthy && first["sides"]["red"]["generated"].Truthy);
            // The enemy's faction changed: generated again to the player's side's cost.
            LevelPlain chinese = C.ChangeBattle(first, factions: Factions("blue", "chinese"));
            Within(chinese);
            Assert.That(Deep(chinese["lead"]), Is.EqualTo(Deep(first["lead"])));
            // The player's side changed: a rolled enemy rolled again to its new cost; one set up by hand kept as it was.
            LevelPlain romans = C.ChangeBattle(first, factions: Factions("red", "romans"));
            Within(romans);
            Assert.That(Deep(romans["sides"]["blue"]), Is.Not.EqualTo(Deep(first["sides"]["blue"])));
            Assert.That(romans["sides"]["red"]["men"][(int)romans["lead"]["index"].Number()]["unit"].Text(), Is.EqualTo("centurion"));
            LevelPlain byHand = C.SettleBattle(WithSide(first, "blue", first["sides"]["blue"].With(("generated", LevelPlain.Of(false)))));
            Assert.That(Deep(C.ChangeBattle(byHand, factions: Factions("red", "romans"))["sides"]["blue"]), Is.EqualTo(Deep(byHand["sides"]["blue"])));
            var six = new List<LevelPlain>();
            for (int i = 0; i < 6; i++) six.Add(red[i]);
            LevelPlain edited = C.SettleBattle(WithSide(first, "red", first["sides"]["red"].With(("men", LevelPlain.Array(six)))));
            Within(C.MatchEnemy(edited));
            Assert.That(C.MatchEnemy(byHand), Is.SameAs(byHand));
            // The same faction rolled again is another army.
            LevelPlain again = C.ChangeBattle(C.ChangeBattle(first, factions: Factions("blue", "chinese")), factions: Factions("blue", "japanese"));
            Assert.That(Deep(again["sides"]["blue"]["men"]), Is.Not.EqualTo(Deep(first["sides"]["blue"]["men"])));
            Assert.That(again["rolls"].Number() > first["rolls"].Number());
        }

        [Test]
        public void ASidesUnitEditsAreKeptAndMadeIntoItsMen_OnlyThatUnitsMenChange_AndTheCostMovesWithThem()
        {
            LevelPlain battle = C.FirstBattle();
            string unit = battle["sides"]["red"]["men"][1]["unit"].Text();
            LevelPlain edited = C.SettleBattle(WithSide(battle, "red", battle["sides"]["red"].With(("edits", O((unit, O(("fed", N(1)), ("women", N(1)), ("bogus", N(3)))), ("nobody", O(("fed", S("lots")))))))));
            Assert.That(Deep(edited["sides"]["red"]["edits"]), Is.EqualTo(Deep(O((unit, O(("fed", N(1)), ("women", N(1))))))));
            List<BodyInputs> before = C.CustomLevelOf(battle).Cast()["red"];
            List<BodyInputs> after = C.CustomLevelOf(edited).Cast()["red"];
            LevelPlain men = edited["sides"]["red"]["men"];
            for (int index = 0; index < men.Count; index++)
            {
                if (men[index]["unit"].Text() == unit) Assert.That(after[index].Sex, Is.EqualTo("female"));
                else Assert.That(RandomArmyTests.Man(after[index]), Is.EqualTo(RandomArmyTests.Man(before[index])));
            }
            double Fed(double share) => C.SideCost(C.SettleBattle(WithSide(battle, "red", battle["sides"]["red"].With(("edits", O((unit, O(("fed", N(share))))))))), "red");
            Assert.That(Fed(0) < Fed(1), Fed(0) + " < " + Fed(1));
        }

        [Test]
        public void AManLoadedFromASavedSetupFightsAsHeWasSaved_EvenOfAUnitHisFactionLacks()
        {
            LevelPlain battle = C.FirstBattle();
            BodyInputs stranger = BodyInputs.JsWith(BodyInputsClone.Of(FirstWarriorOf("romans").Inputs), ("rosterKey", "nobodyKnows"), ("heightCm", 201.0), ("saved", true));
            BodyInputs own = K.Cast.With(C.CustomLevelOf(battle).Cast()["red"][0], ("heightCm", 150.0), ("saved", true));
            LevelPlain ownMan = battle["sides"]["red"]["men"][0].With(("inputs", LevelPlain.OfInputs(own)));
            LevelPlain loaded = C.SettleBattle(WithSide(battle, "red", battle["sides"]["red"].With(("men", A(ownMan, O(("unit", S("nobodyKnows")), ("at", A(N(-10), N(0))), ("inputs", LevelPlain.OfInputs(stranger))))))));
            Assert.That(loaded["sides"]["red"]["men"].Count, Is.EqualTo(2));
            CustomLevel level = C.CustomLevelOf(loaded);
            List<BodyInputs> cast = level.Cast()["red"];
            Assert.That(cast[0].HeightCm, Is.EqualTo(150));
            Assert.That(cast[1].HeightCm, Is.EqualTo(201));
            Assert.That(level.Units["red"].Exists(unit => unit.Id == "nobodyKnows" && unit.Saved));
            // (A man of an unknown unit with no inputs of his own is still dropped.)
            Assert.That(C.SettleBattle(WithSide(battle, "red", O(("men", A(O(("unit", S("nobodyKnows")), ("at", A(N(-10), N(0)))))))))["sides"]["red"]["men"].Count, Is.EqualTo(0));
        }

        /// <summary>
        /// B-CEN: custombattle.js:548 writeCustomBattle of a battle holding a man's own inputs made in code (a man loaded from a saved setup,
        /// `LevelPlain.OfInputs`), written by JSON.stringify (BodyInputsJson) and read back (:537 readCustomBattle): a plain object that is the same
        /// man by JSON, his height and his `saved` mark kept, and the level made of it casts him so.
        /// </summary>
        [Test]
        public void ABattleHoldingASavedMansOwnInputsIsKeptAndComesBackAsHeWasSaved()
        {
            var storage = new MemoryStorage();
            LevelPlain battle = C.FirstBattle();
            BodyInputs own = K.Cast.With(C.CustomLevelOf(battle).Cast()["red"][0], ("heightCm", 150.0), ("saved", true));
            LevelPlain ownMan = battle["sides"]["red"]["men"][0].With(("inputs", LevelPlain.OfInputs(own)));
            LevelPlain kept = C.SettleBattle(WithSide(battle, "red", battle["sides"]["red"].With(("men", A(ownMan)))));
            Assert.That(C.WriteCustomBattle(kept, storage));
            LevelPlain back = C.ReadCustomBattle(storage);
            LevelPlain inputs = back["sides"]["red"]["men"][0]["inputs"];
            Assert.That(inputs.Kind, Is.EqualTo(LevelPlain.Kinds.Object), "read from JSON, a plain object");
            Assert.That(BodyInputsJson.Of(CustomBattles.InputsOf(inputs)), Is.EqualTo(BodyInputsJson.Of(own)), "the same man, by JSON");
            BodyInputs cast = C.CustomLevelOf(back).Cast()["red"][0];
            Assert.That(cast.HeightCm, Is.EqualTo(150));
            Assert.That(cast.Saved, Is.True);
            Assert.That(Deep(back.With(("sides", LevelPlain.Undefined))), Is.EqualTo(Deep(kept.With(("sides", LevelPlain.Undefined)))), "the rest of the battle as it was");
        }

        [Test]
        public void TheSlidersAreKept_TheTier_AndTheEnemyBudgetAsAScaleHeldToItsBounds()
        {
            LevelPlain battle = C.SettleBattle(C.FirstBattle().With(("tier", N(0.9)), ("budgetScale", N(99))));
            Assert.That(battle["tier"].Number(), Is.EqualTo(0.9));
            Assert.That(battle["budgetScale"].Number(), Is.EqualTo(C.C["budget"][1].Number()));
            Assert.That(C.SettleBattle(battle.With(("tier", S("x")), ("budgetScale", LevelPlain.Null)))["budgetScale"].Number(), Is.EqualTo(1));
        }

        [Test]
        public void RandomRollsASideAtTheTier_ThePlayersKeepsItsSizeAndItsGeneralPlayed_TheEnemyCostsThePlayersCostTimesTheBudget()
        {
            LevelPlain battle = C.SettleBattle(C.FirstBattle().With(("tier", N(0.2)), ("budgetScale", N(2))));
            LevelPlain mine = C.RollSide(battle, "red");
            Assert.That(mine["sides"]["red"]["men"].Count, Is.EqualTo(battle["sides"]["red"]["men"].Count));
            Assert.That(mine["sides"]["red"]["generated"].IsUndefined);
            Assert.That(mine["lead"]["corner"].Kind == LevelPlain.Kinds.String && mine["lead"]["corner"].Text() == "red");
            Assert.That(mine["sides"]["red"]["men"][(int)mine["lead"]["index"].Number()]["leads"].Truthy);
            LevelPlain enemy = C.RollSide(battle, "blue");
            Assert.That(enemy["sides"]["blue"]["generated"].Kind == LevelPlain.Kinds.Bool && enemy["sides"]["blue"]["generated"].Bool());
            double target = 2 * C.SideCost(battle, "red");
            Assert.That(C.SideCost(enemy, "blue") <= target && C.SideCost(enemy, "blue") > target * 0.8, C.SideCost(enemy, "blue") + " for " + target);
        }

        [Test]
        public void TheEnemyIsMatchedToTheBudgetScale_AndLeftAloneWhileThePlayersSideHasNobody()
        {
            LevelPlain battle = C.SettleBattle(C.FirstBattle().With(("budgetScale", N(0.5))));
            LevelPlain matched = C.MatchEnemy(battle);
            Assert.That(C.SideCost(matched, "blue") <= C.SideCost(battle, "red") * 0.5 + 1);
            LevelPlain empty = C.SettleBattle(battle.With(("lead", LevelPlain.Null), ("sides", battle["sides"].With(("red", O(("men", A())))))));
            Assert.That(C.MatchEnemy(empty), Is.SameAs(empty));
        }
    }
}
