// Slice C9a: the two flagship duels' setups against the live source (Golden/flagship-setups.json, unity/Tools~/golden/flagship-setups.mjs):
// the roster entries they name (roster.js warrior and unitNamed over PRESETS), tools/livesim.mjs NAMED's setups, what createSim hands
// createWorld (sim.js:78-80) and what it writes on the world; and the content tables they read (UNIT_NAMES, PLACE_ARENAS) and
// structuredClone over a man's inputs. Numbers by their bits, keys in their order, identity by reference.
using System.Collections;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class FlagshipSetupsGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("flagship-setups");
        private static Tables T => WeaponsFixture.T;
        private static readonly RosterTables Names = RosterTables.Load(name => SimFiles.Read("Data", name));
        private static readonly ArenaSizeTables Sizes = ArenaSizeTables.Load(name => SimFiles.Read("Data", name));

        // ---- the golden's encoding: {"n": f64}, {"u": 0}, {"o": {...}}, arrays, strings, booleans, null -----------------------------------

        private static void Same(object actual, DataNode want, string path)
        {
            if (want.IsNull) Assert.That(actual, Is.Null, path);
            else if (want.IsString) Assert.That(actual, Is.EqualTo(want.Text()), path);
            else if (want.IsBool) Assert.That(actual, Is.EqualTo(want.Bool()), path);
            else if (want.IsArray)
            {
                var list = actual as IList;
                Assert.That(list, Is.Not.Null, path + ": an array");
                Assert.That(list.Count, Is.EqualTo(want.Count), path + ": length");
                for (int i = 0; i < want.Count; i++) Same(list[i], want[i], path + "[" + i + "]");
            }
            else if (want.Has("n"))
            {
                Assert.That(actual, Is.InstanceOf<double>(), path + ": a number");
                Assert.That(SimFiles.Canonical((double)actual), Is.EqualTo(SimFiles.Bits(want["n"])), path + ": bits");
            }
            else if (want.Has("u")) Assert.That(actual, Is.Null, path + ": undefined");
            else
            {
                var record = actual as TableRecord;
                Assert.That(record, Is.Not.Null, path + ": an object");
                var keys = new List<string>();
                foreach (var member in want["o"].Members) keys.Add(member.Key); // js-for-of
                Assert.That(record.Keys, Is.EqualTo(keys), path + ": keys in order");
                for (int i = 0; i < keys.Count; i++)
                {
                    DataNode w = want["o"][keys[i]];
                    if (w.IsObject && w.Has("u")) Assert.That(record.IsUndefined(keys[i]), Is.True, path + "." + keys[i] + ": holds undefined");
                    else
                    {
                        Assert.That(record.IsUndefined(keys[i]), Is.False, path + "." + keys[i] + ": defined");
                        Same(record.Get(keys[i]), w, path + "." + keys[i]);
                    }
                }
            }
        }

        /// <summary>Every record and array reachable from a value, by identity.</summary>
        private static HashSet<object> Reachable(object value, HashSet<object> into = null)
        {
            into = into ?? new HashSet<object>(new ReferenceComparer());
            if (value is TableRecord record)
            {
                if (!into.Add(record)) return into;
                for (int i = 0; i < record.Keys.Count; i++) Reachable(record.Get(record.Keys[i]), into);
            }
            else if (value is IList list && !(value is string))
            {
                if (!into.Add(list)) return into;
                for (int i = 0; i < list.Count; i++) Reachable(list[i], into);
            }
            return into;
        }

        private static bool SharesWith(object value, HashSet<object> pool)
        {
            foreach (object made in Reachable(value)) if (pool.Contains(made)) return true; // js-for-of
            return false;
        }

        /// <summary>Two C# values the same as JS values (keys in order, numbers by bits, undefined kept).</summary>
        private static void SameValue(object actual, object want, string path)
        {
            if (want is TableRecord w)
            {
                var a = actual as TableRecord;
                Assert.That(a, Is.Not.Null, path);
                Assert.That(a.Keys, Is.EqualTo(w.Keys), path + ": keys");
                for (int i = 0; i < w.Keys.Count; i++)
                {
                    string key = w.Keys[i];
                    Assert.That(a.IsUndefined(key), Is.EqualTo(w.IsUndefined(key)), path + "." + key + ": undefined");
                    SameValue(a.Get(key), w.Get(key), path + "." + key);
                }
            }
            else if (want is IList list && !(want is string))
            {
                var got = actual as IList;
                Assert.That(got, Is.Not.Null, path);
                Assert.That(got.Count, Is.EqualTo(list.Count), path + ": length");
                for (int i = 0; i < list.Count; i++) SameValue(got[i], list[i], path + "[" + i + "]");
            }
            else if (want is double d) Assert.That(SimFiles.Canonical((double)actual), Is.EqualTo(SimFiles.Canonical(d)), path);
            else Assert.That(actual, Is.EqualTo(want), path);
        }

        private static Roster NewRoster() => new Roster(T, Names);

        // ---- the roster entries the duels name ------------------------------------------------------------------------------------------

        [Test]
        public void TheDuelsUnitsAreTheSourcesWarriors_InputsTitlesAndNothingSharedWithPresets()
        {
            Roster roster = NewRoster();
            DataNode rows = Golden["warriors"];
            Assert.That(roster.Warriors.Count, Is.EqualTo(rows.Count), "the ported entries, in WARRIORS' order");
            HashSet<object> presets = Reachable(T.Body.Presets);
            for (int i = 0; i < rows.Count; i++)
            {
                string key = rows[i]["key"].Text();
                RosterEntry entry = roster.Warriors[i];
                Assert.That(entry.Key, Is.EqualTo(key), "WARRIORS[" + i + "]");
                Assert.That(entry.Title, Is.EqualTo(rows[i]["title"].Text()), key + ": title (unitNamed)");
                Same(entry.Inputs, rows[i]["inputs"], key + ".inputs");
                Assert.That(SharesWith(entry.Inputs, presets), Is.EqualTo(rows[i]["sharesWithPresets"].Bool()), key + ": structuredClone shares nothing with PRESETS");
                Assert.That(roster.InputsOf(key), Is.SameAs(entry.Inputs), key + ": WARRIOR.get(key) is the entry's inputs");
            }
            Assert.That(roster.Warrior("templar"), Is.Null, "an entry not ported is none");
        }

        [Test]
        public void TheRosterLeavesPresetsAsBodyHasThem()
        {
            // roster.js:172 renames PRESETS in the source; the port does not (Roster.cs head): building a roster changes no table.
            string before = T.Body.Presets["knight"].Name;
            NewRoster();
            Assert.That(T.Body.Presets["knight"].Name, Is.EqualTo(before));
            Assert.That(before, Is.EqualTo("Sir Edric"), "body.js's name");
        }

        [Test]
        public void UnitNamesIsTheSourcesTable()
        {
            Assert.That(Names.UnitNames["plate"], Is.EqualTo("Noble Knight"));
            Assert.That(Names.UnitNames["tosei"], Is.EqualTo("One-Eyed Dragon"));
            Assert.That(Names.UnitNames["murmillo"], Is.EqualTo("Murmillo"));
            Assert.That(Names.UnitNames["retiarius"], Is.EqualTo("Retiarius"));
            Assert.That(Names.UnitNames.KeyAt(0), Is.EqualTo("plate"), "UNIT_NAMES' order");
            Assert.That(Names.UnitNames["nobody"], Is.Null);
        }

        // ---- the two named setups, createSim's call and its world -----------------------------------------------------------------------

        [Test]
        public void TheNamedSetupsAreLivesims()
        {
            Roster roster = NewRoster();
            HashSet<object> presets = Reachable(T.Body.Presets);
            var inRoster = new HashSet<object>(new ReferenceComparer());
            for (int i = 0; i < roster.Warriors.Count; i++) Reachable(roster.Warriors[i].Inputs, inRoster);
            DataNode rows = Golden["setups"];
            Assert.That(rows.Count, Is.EqualTo(2));
            for (int i = 0; i < rows.Count; i++)
            {
                string fight = rows[i]["fight"].Text();
                BoutSetup setup = FlagshipDuels.Named(roster, fight);
                DataNode want = rows[i]["setup"]["o"];
                var keys = new List<string>();
                foreach (var member in want.Members) keys.Add(member.Key); // js-for-of
                Assert.That(string.Join(",", keys), Is.EqualTo("mode,scenario,muster,entries,seed,place,general,battleMode,simQuality"), fight + ": the setup's keys (BoutSetup.cs head)");
                Same(setup.Mode, want["mode"], fight + ".mode");
                Same(setup.Scenario, want["scenario"], fight + ".scenario");
                Same(setup.Muster, want["muster"], fight + ".muster");
                Same(setup.Seed, want["seed"], fight + ".seed");
                Same(setup.Place, want["place"], fight + ".place");
                Same(setup.General, want["general"], fight + ".general");
                Same(setup.BattleMode, want["battleMode"], fight + ".battleMode");
                Same(setup.SimQuality, want["simQuality"], fight + ".simQuality");
                Assert.That(setup.LargeBattle, Is.Null, fight + ": no largeBattle");
                Assert.That(setup.Posts, Is.Null, fight + ": no posts");
                DataNode entries = want["entries"];
                Assert.That(setup.Entries.Count, Is.EqualTo(entries.Count), fight + ": men");
                for (int e = 0; e < entries.Count; e++)
                {
                    Same(setup.Entries[e].Inputs, entries[e]["o"]["inputs"], fight + ".entries[" + e + "].inputs");
                    Same(setup.Entries[e].Corner, entries[e]["o"]["corner"], fight + ".entries[" + e + "].corner");
                    Assert.That(SharesWith(setup.Entries[e].Inputs, inRoster), Is.EqualTo(rows[i]["entriesShareWithRoster"].Bool()), fight + ": structuredClone of the roster's inputs");
                    Assert.That(SharesWith(setup.Entries[e].Inputs, presets), Is.EqualTo(rows[i]["entriesShareWithPresets"].Bool()), fight + ": nothing of PRESETS");
                }
            }
            Assert.That(FlagshipDuels.Named(roster, "duel-sengoku", 9).Seed, Is.EqualTo(9), "a seed given is the setup's");
            Assert.That(FlagshipDuels.Named(roster, "duel-field"), Is.Null, "NAMED holds the two");
        }

        [Test]
        public void CreateSimHandsCreateWorldTheSourcesCallAndWritesItsWorld()
        {
            Roster roster = NewRoster();
            var places = new PlaceArenas(Sizes);
            DataNode rows = Golden["setups"];
            for (int i = 0; i < rows.Count; i++)
            {
                string fight = rows[i]["fight"].Text();
                BoutSetup setup = FlagshipDuels.Named(roster, fight);
                IBoutLevel level = SimSetup.SimLevel(setup);
                Same(level, rows[i]["level"], fight + ": simLevel");

                DataNode call = rows[i]["call"];
                var keys = new List<string>();
                for (int k = 0; k < call["keys"].Count; k++) keys.Add(call["keys"][k].Text());
                Assert.That(string.Join(",", keys), Is.EqualTo("seed,arena,rules,formation,place,climate,general"), fight + ": createWorld's options (WorldCall)");
                WorldCall made = null;
                World world = SimSetup.CreateSim(setup, places, c => { made = c; return new World(T); });
                Assert.That(made.Entries, Is.SameAs(setup.Entries), fight + ": setup.entries itself");
                Same(made.Seed, call["seed"], fight + ".seed");
                string place = setup.Place;
                Assert.That(call["arena"]["="].Text(), Is.EqualTo("PLACE_ARENAS." + place), fight + ": the place's floor, the table's own");
                Assert.That(made.Arena, Is.SameAs(places.Of(place)), fight + ": PLACE_ARENAS[place] by reference");
                DataNode floor = call["arenaValue"]["o"];
                Assert.That(SimFiles.Canonical(made.Arena.HalfX), Is.EqualTo(SimFiles.Bits(floor["halfX"]["n"])), fight + ".arena.halfX");
                Assert.That(SimFiles.Canonical(made.Arena.HalfZ), Is.EqualTo(SimFiles.Bits(floor["halfZ"]["n"])), fight + ".arena.halfZ");
                Assert.That(made.Arena.Ring, Is.Null, fight + ".arena.ring");
                Assert.That(made.Arena.Drop, Is.Null, fight + ".arena.drop");
                Same(made.Rules, call["rules"], fight + ".rules");
                Same(made.Formation, call["formation"], fight + ".formation");
                Same(made.Place, call["place"], fight + ".place");
                Same(made.Climate, call["climate"], fight + ".climate");
                Same(made.General, call["general"], fight + ".general");

                // The live createSim's world: what createSim writes, and what createWorld (C7.1) makes of the call.
                DataNode live = rows[i]["world"];
                Assert.That(world.LargeBattle, Is.EqualTo(live["largeBattle"].Bool()), fight + ": world.largeBattle");
                Assert.That(SimSetup.SimQualityOf(setup), Is.EqualTo(live["simQuality"].Text()), fight + ": world.simQuality");
                Assert.That(made.Place, Is.EqualTo(live["place"].Text()), fight + ": world.place");
                Same(made.Arena.HalfX, live["arenaHalf"][0], fight + ": the world's floor, x");
                Same(made.Arena.HalfZ, live["arenaHalf"][1], fight + ": the world's floor, z");
                Assert.That(live["rules"]["o"].Count, Is.EqualTo(0), fight + ": createWorld's own rules ({}), none given");
                DataNode men = live["men"];
                Assert.That(made.Entries.Count, Is.EqualTo(men.Count), fight + ": men");
                for (int m = 0; m < men.Count; m++)
                {
                    Assert.That(made.Entries[m].Corner, Is.EqualTo(men[m]["corner"].Text()), fight + ": man " + m + "'s corner");
                    Assert.That(made.Entries[m].Inputs.Name, Is.EqualTo(men[m]["name"].Text()), fight + ": man " + m + "'s name");
                }
            }
        }

        [Test]
        public void CreateSimThrowsWhereTheSourceReachesWhatIsNotPorted()
        {
            var places = new PlaceArenas(Sizes);
            Assert.That(() => SimSetup.SimLevel(new BoutSetup { Scenario = "sekigahara" }), Throws.TypeOf<NotPortedException>(), "a battle (scenarios.js battleOf)");
            Assert.That(SimSetup.SimLevel(new BoutSetup { Scenario = "" }), Is.Null, "`!setup.scenario`");
            Assert.That(() => SimSetup.CreateSim(new BoutSetup { Place = "ring", BattleMode = true }, places, c => new World(T)), Throws.TypeOf<NotPortedException>(), "armGenerals");
            // (The posts are ported, E-MODES: sim.js:80 `{ noStandards: true }` where the level gives no rules; a plain object is not typed posts.)
            Assert.That(SimSetup.WorldCallOf(new BoutSetup { Place = "ring", Posts = new Hacs.Game.Modes.StandPosts() }, null, places).Rules.NoStandards, Is.True, "the posts' rules");
            Assert.That(() => SimSetup.CreateSim(new BoutSetup { Place = "ring", Posts = new object() }, places, c => new World(T)), Throws.TypeOf<NotPortedException>(), "untyped posts");
            World given = SimSetup.CreateSim(new BoutSetup { Place = "ring", LargeBattle = true }, places, c => new World(T));
            Assert.That(given.LargeBattle, Is.True, "`setup.largeBattle ?? ...`");
            Assert.That(SimSetup.SimQualityOf(new BoutSetup { SimQuality = "low" }), Is.EqualTo("low"));
            Assert.That(SimSetup.WorldCallOf(new BoutSetup { Place = "nowhere" }, null, places).Arena, Is.Null, "no floor: createWorld's default ring");
        }

        // ---- the places' floors and structuredClone -------------------------------------------------------------------------------------

        [Test]
        public void PlaceArenasAreTheTablesFloorsOneObjectEach()
        {
            var places = new PlaceArenas(Sizes);
            TableMap<PlaceArena> table = Sizes.PlaceArenas;
            Assert.That(table.KeyAt(0), Is.EqualTo("ring"), "PLACE_ARENAS' order");
            for (int i = 0; i < table.Count; i++)
            {
                string place = table.KeyAt(i);
                PlaceArena floor = table.ValueAt(i);
                if (floor.Has("own"))
                {
                    Assert.That(() => places.Of(place), Throws.TypeOf<NotPortedException>(), place + ": `own` (C9b)");
                    continue;
                }
                Arena arena = places.Of(place);
                Assert.That(places.Of(place), Is.SameAs(arena), place + ": one object");
                Assert.That(arena.HalfX, Is.EqualTo(floor.HalfX), place);
                Assert.That(arena.HalfZ, Is.EqualTo(floor.HalfZ), place);
                Assert.That(arena.Ring, Is.EqualTo(floor.Ring), place);
                Assert.That(arena.Drop == null, Is.EqualTo(floor.Drop == null), place);
            }
            Arena subway = places.Of("subway");
            Assert.That(Sizes.PlaceArenas["subway"], Is.SameAs(Sizes.SubwayArena), "PLACE_ARENAS.subway is SUBWAY_ARENA");
            Assert.That(subway.Drop.Reason, Is.EqualTo("fell onto the tracks"));
            Assert.That(SimFiles.Canonical(subway.Drop.At), Is.EqualTo(SimFiles.Canonical(1.35 + 0.75)));
            Assert.That(places.Of("sengoku"), Is.Not.SameAs(new PlaceArenas(Sizes).Of("sengoku")), "one per PlaceArenas (per run)");
            Assert.That(places.Of(null), Is.Null);
        }

        [Test]
        public void StructuredCloneOfEveryPresetIsEqualAndSharesNothing()
        {
            TableMap<BodyInputs> presets = T.Body.Presets;
            for (int i = 0; i < presets.Count; i++)
            {
                BodyInputs original = presets.ValueAt(i);
                BodyInputs copy = BodyInputsClone.Of(original);
                SameValue(copy, original, presets.KeyAt(i));
                Assert.That(SharesWith(copy, Reachable(original)), Is.False, presets.KeyAt(i) + ": nothing shared");
                Assert.That(copy.HasBuild, Is.EqualTo(original.HasBuild), presets.KeyAt(i) + ": HasBuild");
            }
            Assert.That(BodyInputsClone.Of(null), Is.Null);
        }

        [Test]
        public void StructuredCloneKeepsAnObjectMetTwiceOneObject()
        {
            BodyOutfitKit kit = BodyOutfitKit.JsLiteral(("kind", "knight"), ("design", 1.0));
            BodyInputs inputs = BodyInputs.JsLiteral(("name", "x"), ("outfit", BodyOutfit.JsLiteral(("kind", "knight"), ("design", 0.0), ("helm", kit), ("arms", kit))), ("frame", Engine.JsValue.Undefined));
            BodyInputs copy = BodyInputsClone.Of(inputs);
            Assert.That(copy.Outfit.Helm, Is.SameAs(copy.Outfit.Arms), "one object met twice");
            Assert.That(copy.Outfit.Helm, Is.Not.SameAs(kit));
            Assert.That(copy.Keys, Is.EqualTo(new[] { "name", "outfit", "frame" }));
            Assert.That(copy.IsUndefined("frame"), Is.True, "a key holding undefined keeps it");
        }
    }
}
