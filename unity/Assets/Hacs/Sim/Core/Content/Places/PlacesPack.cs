// The places' table objects on HACS's pack (slice B7): what HacsPack registers, with the places' own in.
// - places/pyongyang.js: its holder (PyongyangModule: PYONGYANG_PLACE, PYONGYANG_WEATHER), where HacsPack registers NoTableYet.
// - scenarios.js: SCENARIOS.pyongyang's arena (scenarios.js:2521 `{ halfX: 14, halfZ: 9, get terrain() { return pyongyangTownTerrain(); } }`)
//   as the engine's Arena with its floor, pyongyang.js:906 pyongyangTownTerrain() (PyongyangTown.TownTerrain): the module's data holds the
//   arena's halfX and halfZ and lists the getter (gen-scenarios.mjs, not called), so ScenariosModule leaves it a data node; a probe record
//   lists the floor at `scenarios.js:SCENARIOS.pyongyang.arena.terrain` (world.arena is battleOf's drawn-apart copy, scenarios.js:1036
//   `{ ...level.arena, halfX }` of the wings' arena, the getter's value copied into it), so the codec binds the record's terrain, its
//   solids, their heights and its normal to these Tables' objects, each checked against its row (SnapshotCodec.BindListed).
// HacsPack.cs (B3-T's tonight) is to register through Placed (unity/Docs~/lead/needs/b7.md); until then a run that needs the places loads
// its Tables with PlacesPack.LoadTables.
using System;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    public sealed class PlacesPack : ITablesPack
    {
        /// <summary>The engine's Tables with HACS's pack and the places' objects in it.</summary>
        public static Tables LoadTables(Func<string, string> readData) => Tables.Load(readData, new PlacesPack());

        public void RegisterIdentityModules(Action<string, object> register, Func<string, string> readData)
        {
            var places = new PlacedModules(readData);
            new HacsPack().RegisterIdentityModules((file, holder) => register(file, places.Placed(file, holder)), readData);
        }

        /// <summary>
        /// The places a run's Tables hold (one of each per Tables, as the source makes each once), and the holder a module is registered with
        /// once they are in: HacsPack's registration passes each (file, holder) through <see cref="Placed"/>.
        /// </summary>
        public sealed class PlacedModules
        {
            /// <summary>
            /// physics/config.js's WORLD.terrain (the cell and margin createTerrain grids by), read from the Tables' own data: a second Config
            /// equal to Tables.Config, read again because ITablesPack registers before the Tables exist. When HacsPack calls through
            /// (needs/b7.md 1), take the Tables' Config here, so a changed config cannot disagree with the floor's grid.
            /// </summary>
            private readonly Config _config;

            public readonly PyongyangTown Pyongyang;

            public PlacedModules(Func<string, string> readData)
            {
                _config = Config.Read(Data.Parse(readData("physics-config.json"), "physics-config.json"));
                Pyongyang = new PyongyangTown(PyongyangTables.Load());
            }

            /// <summary>The holder <paramref name="file"/> is registered with: the places' own for places/pyongyang.js, scenarios.js's with its floors in.</summary>
            public object Placed(string file, object holder)
            {
                if (file == "places/pyongyang.js") return new PyongyangModule(Pyongyang.Tables);
                if (file == "scenarios.js" && holder is ScenariosModule scenarios) WithFloors(scenarios);
                return holder;
            }

            /// <summary>SCENARIOS' levels whose floor is a place's getter, given it (the module's other levels as they are).</summary>
            private void WithFloors(ScenariosModule module)
            {
                const string key = "pyongyang";
                if (!module.Scenarios.TryGetValue(key, out ScenarioObjects own)) throw new InvalidOperationException("scenarios.js SCENARIOS has no " + key);
                if (!(own.Arena is DataNode node))
                    throw new InvalidOperationException("scenarios.js SCENARIOS." + key + ".arena is read already (" + (own.Arena?.GetType().Name ?? "null") + "): the place's floor would be given twice");
                // scenarios.js:2521: the getter is the literal's last key, after halfX and halfZ (the data's two, in that order).
                string[] keys = KeysOf(node);
                if (keys.Length != 2 || keys[0] != "halfX" || keys[1] != "halfZ")
                    throw new NotPortedException("scenarios.js SCENARIOS." + key + ".arena: keys " + string.Join(",", keys) + " (B7 reads halfX, halfZ and the getter terrain)");
                Arena arena = PackReaders.ArenaOf(node, "scenarios.js SCENARIOS." + key + ".arena");
                arena.Terrain = Pyongyang.TownTerrain(_config);
                arena.JsSet("terrain");
                module.Scenarios[key] = new ScenarioObjects(arena, own.Rules, own.Fighters);
            }

            private static string[] KeysOf(DataNode node)
            {
                var keys = new System.Collections.Generic.List<string>();
                foreach (System.Collections.Generic.KeyValuePair<string, DataNode> member in node.Members) keys.Add(member.Key); // js-for-of (the level's arena object)
                return keys.ToArray();
            }
        }

        /// <summary>
        /// The value of a level's floor getter (scenarios.js:2521 SCENARIOS.pyongyang.arena, :2529 its wings' arena: both `get terrain()`, the
        /// one pyongyangTownTerrain()) as these Tables hold it: what `{ ...arena }` copies into a drawn-apart floor (scenarios.js:1036). Null
        /// where the Tables hold none (loaded without the places).
        /// </summary>
        public static TerrainData FloorOf(Tables tables, string level) =>
            new SnapshotCodec(tables).TableObjectAt("scenarios.js:SCENARIOS." + level + ".arena.terrain") as TerrainData;
    }
}
