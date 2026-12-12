// Pyongyang as the sim reads it (slice B7): src/places/pyongyang.js, as far as a world holds or meets it.
// - pyongyang.js:842 pyongyangSolids(): the place's solids, everything a walker's body meets. The place's plan (pyongyangPlan, :256: its
//   seeded noise, made once, from no input) and the town kit's solid makers are its layout; the solids are read from the module as made
//   (PyongyangTables, gen-pyongyang.mjs), and compiled here by the engine's createTerrain (Physics/Terrain.cs), as the source compiles them.
// - pyongyang.js:906-912 pyongyangTownTerrain(): the town fight's floor (scenarios.js:2521, :2529, SCENARIOS.pyongyang's arena and its
//   wings' arena, each `get terrain()`), the solids moved by -PY_TOWN_FIGHT.at (pyongyang-city.js:41), made once: one TerrainData per
//   PyongyangTown, as the module keeps one (`pyTownTerrainMade`).
// - pyongyangPlan().outside: the field of ground before the west wall, a works' `ground` (story/battles/03-pyongyang.js:183,
//   custombattle.js:214), the engine's Ground; made once with the plan, so one object per PyongyangTown.
// - PYONGYANG_PLACE and PYONGYANG_WEATHER: the module's tables a world holds objects of (the night level's `townWeather`: the place's fog
//   and the night's mist), held as the world holds them by PyongyangModule, the holder the content pack registers for places/pyongyang.js
//   (PlacesPack), which the night level's own objects take them from (LevelObjects, StagesTables.Foreign).
// What the town kit draws (pyongyang.js's builders, townkit/*) is the viewer's.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    /// <summary>places/pyongyang.js as the sim reads it: the place's solids, the town fight's floor and the field before the wall.</summary>
    public sealed class PyongyangTown
    {
        private readonly PyongyangTables _tables;
        private TerrainData _townTerrain;
        private Ground _outside;

        public PyongyangTown(PyongyangTables tables)
        {
            _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        }

        /// <summary>The module's data (gen-pyongyang.mjs).</summary>
        public PyongyangTables Tables => _tables;

        /// <summary>pyongyang-city.js:41 PY_TOWN_FIGHT.at: the town fight's middle, [x, z] in the place.</summary>
        public double[] TownFightAt => Numbers(_tables.Tables["PY_TOWN_FIGHT"]["at"]);

        /// <summary>pyongyang.js:842 pyongyangSolids(): the place's solids, a new list (and new objects) each call, as the source makes them.</summary>
        public List<SolidSpec> Solids()
        {
            DataNode list = _tables.Tables["SOLIDS"];
            var solids = new List<SolidSpec>(list.Count);
            for (int i = 0; i < list.Count; i++) solids.Add(SolidOf(list[i], "pyongyangSolids()[" + i + "]"));
            return solids;
        }

        /// <summary>
        /// pyongyang.js:906 pyongyangTownTerrain(): the place's solids moved by -PY_TOWN_FIGHT.at (:909-910, `{ ...solid, at: [solid.at[0] - x,
        /// solid.at[1] - z] }`), compiled (terrain.js createTerrain, no sea); made once (:907, :911), the same object every call after.
        /// </summary>
        public TerrainData TownTerrain(Config config)
        {
            if (_townTerrain != null) return _townTerrain;
            double[] fight = TownFightAt;
            double x = fight[0], z = fight[1];
            List<SolidSpec> solids = Solids();
            var moved = new List<SolidSpec>(solids.Count);
            for (int i = 0; i < solids.Count; i++) moved.Add(MovedTo(solids[i], new[] { solids[i].At[0] - x, solids[i].At[1] - z }));
            _townTerrain = Terrain.CreateTerrain(config, moved);
            return _townTerrain;
        }

        /// <summary>pyongyangPlan().outside (pyongyang.js:256): the field before the wall as a works' `ground`; made once with the plan.</summary>
        public Ground Outside()
        {
            if (_outside != null) return _outside;
            DataNode n = _tables.Tables["OUTSIDE"];
            var ground = new Ground();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of (the generator's object, in the plan's key order)
            {
                switch (member.Key)
                {
                    case "at": ground.At = Numbers(member.Value); break;
                    case "size": ground.Size = Numbers(member.Value); break;
                    case "cells": ground.Cells = Numbers(member.Value); break;
                    case "heights": ground.Heights = Numbers(member.Value); break;
                    default: throw new NotPortedException("places/pyongyang.js pyongyangPlan().outside." + member.Key + " (B7: the Ground has no " + member.Key + ")");
                }
            }
            _outside = ground;
            return ground;
        }

        /// <summary>A solid's object as the module made it, as the engine's SolidSpec; a key the spec holds no field for is thrown, never dropped.</summary>
        public static SolidSpec SolidOf(DataNode n, string at)
        {
            var solid = new SolidSpec();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of (the solid's own keys, in its order)
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "kind": solid.Kind = v.Text(); break;
                    case "at": solid.At = Numbers(v); break;
                    case "size": solid.Size = Numbers(v); break;
                    case "yaw": solid.Yaw = v.Number(); break;
                    case "top": solid.Top = v.Number(); break;
                    case "bottom": solid.Bottom = v.Number(); break;
                    case "from": solid.From = v.Number(); break;
                    case "to": solid.To = v.Number(); break;
                    case "steps": solid.Steps = v.Number(); break;
                    case "rise": solid.Rise = v.Number(); break;
                    case "cells": solid.Cells = Numbers(v); break;
                    case "heights": solid.Heights = Numbers(v); break;
                    case "id": solid.Id = v.Text(); break;
                    case "style": solid.Style = v.Text(); break;
                    default: throw new NotPortedException("places/pyongyang.js " + at + "." + member.Key + " (B7: the engine's SolidSpec has no " + member.Key + ")");
                }
            }
            return solid;
        }

        /// <summary>`{ ...solid, at }`: the solid with its other keys as they are and a new `at`.</summary>
        private static SolidSpec MovedTo(SolidSpec s, double[] at) => new SolidSpec
        {
            Kind = s.Kind, At = at, Size = s.Size, Yaw = s.Yaw, Top = s.Top, Bottom = s.Bottom, From = s.From, To = s.To, Steps = s.Steps, Rise = s.Rise,
            Cells = s.Cells, Heights = s.Heights, Id = s.Id, Style = s.Style,
        };

        internal static double[] Numbers(DataNode list)
        {
            var items = new double[list.Count];
            for (int i = 0; i < items.Length; i++) items[i] = list[i].Number();
            return items;
        }
    }

    /// <summary>
    /// places/pyongyang.js's exported tables a world holds objects of by reference (census-byref.json: PYONGYANG_PLACE.fog,
    /// PYONGYANG_WEATHER.night.mist, which the night level's `townWeather` holds, `{ name: 'night', ...PYONGYANG_WEATHER.night }`), as far
    /// as a world holds them and as the world holds them (TownWeather.fog, .mist: number arrays), as Scenarios/PackModules.cs's modules do:
    /// the holder the content pack registers for the module (Tables.Pack.cs ITablesPack: a public field per export, named as gen-tables-lib.mjs
    /// names it), so a record's rows listed there bind to these arrays and the night level holds them (LevelObjects, StagesTables.Foreign).
    /// A weather's `fog` is PYONGYANG_PLACE.fog (pyongyang.js:992-1005), which a record lists there: not held again here.
    /// </summary>
    public sealed class PyongyangModule
    {
        public readonly PyongyangPlaceObjects PyongyangPlace;
        /// <summary>PYONGYANG_WEATHER, each weather by its key in the module's order.</summary>
        public readonly OrderedMap<string, PyongyangWeatherObjects> PyongyangWeather = new OrderedMap<string, PyongyangWeatherObjects>();

        public PyongyangModule(PyongyangTables tables)
        {
            DataNode place = tables.Tables["PYONGYANG_PLACE"];
            PyongyangPlace = new PyongyangPlaceObjects(place.Has("fog") ? PyongyangTown.Numbers(place["fog"]) : null);
            foreach (KeyValuePair<string, DataNode> weather in tables.Tables["PYONGYANG_WEATHER"].Members) // js-for-of
                PyongyangWeather[weather.Key] = new PyongyangWeatherObjects(weather.Value.Has("mist") ? PyongyangTown.Numbers(weather.Value["mist"]) : null);
        }
    }

    /// <summary>pyongyang.js:39 PYONGYANG_PLACE, as far as a world holds it: its fog.</summary>
    public sealed class PyongyangPlaceObjects
    {
        [Js("fog")] public readonly double[] Fog;

        public PyongyangPlaceObjects(double[] fog) { Fog = fog; }
    }

    /// <summary>A weather of pyongyang.js:991 PYONGYANG_WEATHER, as far as a world holds it: its mist.</summary>
    public sealed class PyongyangWeatherObjects
    {
        [Js("mist")] public readonly double[] Mist;

        public PyongyangWeatherObjects(double[] mist) { Mist = mist; }
    }
}
