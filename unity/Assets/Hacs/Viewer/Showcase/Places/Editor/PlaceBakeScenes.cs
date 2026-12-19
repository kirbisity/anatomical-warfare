using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Content;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Viewer.Land;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places.Editor
{
    /// <summary>
    /// The proof places as editor scenes (P-BAKE): each stood once from the data the game already has, the way a person would build it in the editor, so its bake can be
    /// checked against the hand-built floor (BAKED-PLACE.md section 7). The floor is a BakeFloor typed with the fought floor's numbers; the land under the field's floor a
    /// BakeHeightField holding the viewer's lie (Land/EnvLie, the source's lie to the bit); Sarhu's mud a BakeSoft with the level's numbers; Pyongyang's town 931 boxes
    /// under Placed, one BoxCollider each, drawn as the viewer draws the sim (z turned over), each with its BakeSolid (kind, the numbers a box cannot hold, and the
    /// source's own numbers). The look (terrain layers, cover, dressing) is not here: these scenes are the sim's data, built in the editor. A scene that exists is left
    /// as it is unless asked to stand it again.
    /// </summary>
    public static class PlaceBakeScenes
    {
        public const string Root = "Assets/Hacs/Viewer/Showcase/Places/BakeScenes/";

        /// <summary>The proof places (a level's world 0 floor, BAKED-PLACE.md section 7), in the order they are proven.</summary>
        public static readonly string[] ProofKeys = { "field", "sarhu", "pyongyangtown" };

        /// <summary>
        /// The places baked as their duel floor (<see cref="HandBuilt"/>: sim.js createSim's PLACE_ARENAS[place] laid on its ground by createWorld), in the order the
        /// batch took them: agincourt (its lie; its land file waits); the open grounds; the water places; the forts and walled towns. Not here: field, sarhu and pyongyangtown (their
        /// pack files are the levels' proof floors), canaltown and pyongyang (PLACE_ARENAS `own`: PlaceArenas has no duel floor of them).
        /// </summary>
        public static readonly string[] DuelKeys =
        {
            "agincourt",
            "meadow", "plain", "mobei", "catalaunian", "carrhae", "cajamarca", "cerignola", "lastgate", "edoMansion", "coastVillage", "town", "colosseum", "stage",
            "dunnottar", "ring", "stadium", "subway",
            "jiangnan", "pearlRiver", "port",
            "coastFort", "hospitallerFort", "sengoku",
        };

        /// <summary>Every place with a bake scene.</summary>
        public static string[] Keys
        {
            get
            {
                var all = new List<string>(ProofKeys);
                all.AddRange(DuelKeys);
                return all.ToArray();
            }
        }

        /// <summary>
        /// The hand-built duel floor of <paramref name="place"/>: createWorld's `world.arena` for sim.js createSim's call at the place (the PLACE_ARENAS object,
        /// PlaceArenas), with HACS's content (its lie). No men: the floor
        /// is made before any man is placed (physics.js:2321, arenaOnItsGround). The land file seam (T0) is not asked, as the game does not ask it.
        /// </summary>
        public static Arena HandBuilt(string place, Arena given = null)
        {
            var data = CSharpSim.Data;
            Tables t = data.T;
            Arena arena = given ?? new PlaceArenas(ArenaSizeTables.Load(data.ReadData)).Of(place);
            var options = WorldContent.Load(t).Given(new WorldOptions { Seed = 1, Arena = arena, Place = place });
            return global::Hacs.Sim.Engine.Sim.CreateWorld(t, new List<WorldEntry>(), options).Arena;
        }

        public static string ScenePath(string key) => Root + key + ".unity";

        /// <summary>
        /// The levels as the game reads them, without baked floors (the hand-built reference: each level's floor from its generated tables). The fought floors of the
        /// proof levels' world 0 (`thirty` at the field, `byeokjegwan` at Sarhu) are typed into the BakeFloor at the level's fought size
        /// (Scenarios.FoughtSize, BAKED-PLACE.md section 11: the field's 16 x 9 widened for its armies to 22.25 x 9).
        /// </summary>
        public static Scenarios Levels
        {
            get
            {
                if (_levels != null) return _levels;
                Tables t = CSharpSim.Data.T;
                return _levels = new Scenarios(t, new CastMakers(t, CastTables.Load()), ScenariosTables.Load(), new ArmyThemes(t, ArmyThemesTables.Load()));
            }
        }

        private static Scenarios _levels;

        /// <summary>
        /// The levels fought at <paramref name="place"/> whose floor the format holds (half sizes, flags, its lie, soft ground; not solids), in SCENARIOS' order. A level
        /// with works of its own (walls, stakes, ditches, a breach, placeDraws: <see cref="LaidOver"/>) is among them: the hub's seam lays those over the baked floor
        /// (the hub's call, 2026-12-13), so only its floor is baked, and it goes into <paramref name="waiting"/> with its works' names until the seam is there to wire it.
        /// </summary>
        public static List<string> LevelsAt(string place, List<string> waiting = null)
        {
            var levels = new List<string>();
            foreach (string key in Levels.Keys())
            {
                ScenarioLevel level = Levels.BattleOf(key);
                if (level.Scene != place) continue;
                Arena a = Levels.ArenaOf(level);
                if (a == null) continue;
                if (a.Terrain != null)
                {
                    waiting?.Add(key + " (solids)");
                    continue;
                }
                string laid = LaidOver(a.Works);
                if (laid != null) waiting?.Add(key + " (its own " + laid + " laid over the baked floor)" + (Array.IndexOf(Unwired, key) >= 0 ? ", held unwired" : ""));
                levels.Add(key);
            }
            return levels;
        }

        /// <summary>A level's own works that the baked floor does not hold and the seam lays over it: their names, or null for none.</summary>
        public static string LaidOver(Works w)
        {
            if (w == null) return null;
            var names = new List<string>();
            if (w.Walls != null) names.Add("walls");
            if (w.Stakes != null) names.Add("stakes");
            if (w.Ditches != null) names.Add("ditches");
            if (w.PlaceDraws != null) names.Add("placeDraws");
            if (w.Breach != null) names.Add("breach");
            if (w.Ladders != null) names.Add("ladders");
            if (w.Gatehouse != null) names.Add("gatehouse");
            return names.Count == 0 ? null : string.Join(", ", names);
        }

        /// <summary>The hand-built floor of <paramref name="level"/>: createWorld's `world.arena` for the level's own floor (Scenarios.ArenaOf, its fought size) at its scene.</summary>
        public static Arena LevelFloor(string level)
        {
            ScenarioLevel l = Levels.BattleOf(level);
            return HandBuilt(l.Scene, Levels.ArenaOf(l));
        }

        /// <summary>
        /// The floors of <paramref name="place"/>'s scene and the level each serves: `main` the duel floor first (no level), then one floor for each level fought there
        /// (<see cref="LevelsAt"/>), named by the first level whose floor it is; a level whose floor is by value one already listed shares it.
        /// </summary>
        public static List<(string Floor, string Level, Arena Arena, bool Wired)> FloorsOf(string place)
        {
            // (the proof places' `main` is their proof level's floor, the duel places' their PLACE_ARENAS floor)
            string proof = place == "field" ? "thirty" : place == "sarhu" ? "byeokjegwan" : null;
            var floors = new List<(string Floor, string Level, Arena Arena, bool Wired)> { ("main", proof, proof != null ? LevelFloor(proof) : HandBuilt(place), false) };
            foreach (string level in LevelsAt(place))
            {
                if (level == proof) continue;
                Arena a = LevelFloor(level);
                string same = null;
                // (SameFloor compares the floor's own data: a level's laid-over works are not the floor's)
                foreach (var f in floors)
                    if (BakedPlaceExport.SameFloor(f.Arena, a) == null) { same = f.Floor; break; }
                floors.Add((same ?? level, level, a, Array.IndexOf(Unwired, level) < 0));
            }
            return floors;
        }

        /// <summary>
        /// Levels whose floor is baked but not named in tables/bakedfloors.json: cerignola, which the hub's BakedWiringTests pins as a level not named (its tables'
        /// floor kept).
        /// </summary>
        public static readonly string[] Unwired = { "cerignola" };

        /// <summary>Each level wired to a floor of the bake scenes' places (<see cref="FloorsOf"/>; not a level whose works wait for the seam): level, place, floor.</summary>
        public static List<(string Level, string Place, string Floor)> Wiring()
        {
            var wired = new List<(string Level, string Place, string Floor)>();
            foreach (string place in Keys)
            {
                if (place == "pyongyangtown") continue;
                foreach (var f in FloorsOf(place))
                    if (f.Level != null && f.Wired) wired.Add((f.Level, place, f.Floor));
            }
            return wired;
        }

        /// <summary>
        /// tables/bakedfloors.json with every level of <see cref="Wiring"/>: the levels it names already (the proof levels') first, as they are, then the bake scenes'
        /// in DuelKeys' order. Returns the levels added.
        /// </summary>
        public static List<string> WriteWiring()
        {
            DataFolder pack = DataFolder.Content();
            DataNode had = Data.ParseJson(pack.Read(BakedFloors.File), BakedFloors.File)["levels"];
            var lines = new List<string>();
            var named = new HashSet<string>();
            foreach (KeyValuePair<string, DataNode> m in had.Members)
            {
                named.Add(m.Key);
                lines.Add(Line(m.Key, m.Value["place"].Text(), m.Value["floor"].Text()));
            }
            var added = new List<string>();
            foreach (var w in Wiring())
            {
                if (named.Contains(w.Level)) continue;
                named.Add(w.Level);
                lines.Add(Line(w.Level, w.Place, w.Floor));
                added.Add(w.Level);
            }
            // (the pack writer's own layout, DataWrite.Pretty, as ContentPackTests holds every pack file to)
            string text = DataWrite.Pretty(Data.Parse("{\"version\":1,\"kind\":\"baked-floors\",\"levels\":{" + string.Join(",", lines) + "}}", BakedFloors.File));
            File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "Content", BakedFloors.File), text);
            return added;
        }

        private static string Line(string level, string place, string floor) => "\"" + level + "\":{\"place\":\"" + place + "\",\"floor\":\"" + floor + "\"}";

        [MenuItem("Hacs/Places/Stand the proof bake scenes (new ones only)")]
        public static void BuildAll()
        {
            foreach (string key in Keys) Debug.Log("[place bake] " + key + ": " + (Build(key) ?? "exists, left as it is"));
        }

        /// <summary>-placeKeys a,b [-placeForce]: stand those proof scenes.</summary>
        public static void BuildFromArgs()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            bool force = Array.IndexOf(args, "-placeForce") >= 0;
            int at = Array.IndexOf(args, "-placeKeys");
            string[] keys = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : Keys;
            foreach (string key in keys) Debug.Log("[place bake] " + key + ": " + (Build(key, force) ?? "exists, left as it is"));
        }

        /// <summary>-placeKeys a,b [-placeForce]: stand those scenes (new ones only, unless forced), then bake each into the content pack (PlaceBaker.Write).</summary>
        public static void BuildAndBakeFromArgs()
        {
            BuildFromArgs();
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, "-placeKeys");
            string[] keys = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : Keys;
            DataFolder pack = DataFolder.Content();
            foreach (string key in keys)
            {
                var scene = EditorSceneManager.OpenScene(ScenePath(key), OpenSceneMode.Single);
                var report = new PlaceBaker.Report();
                BakedPlace place = PlaceBaker.Bake(PlaceBaker.FindRoot(scene), new PlaceBaker.Options(), report);
                List<string> written = PlaceBaker.Write(place, pack);
                Debug.Log("[place bake] " + key + ": " + report + "\n  wrote " + string.Join(", ", written));
            }
            if (Array.IndexOf(args, "-placeWire") < 0) return;
            Debug.Log("[place bake] wired in " + BakedFloors.File + ": " + string.Join(", ", WriteWiring()));
            var waiting = new List<string>();
            foreach (string key in DuelKeys) LevelsAt(key, waiting);
            Debug.Log("[place bake] levels with works of their own: " + string.Join("; ", waiting));
        }

        /// <summary>Stands <paramref name="key"/>'s scene and saves it: its path, or null where it exists and <paramref name="force"/> is false.</summary>
        public static string Build(string key, bool force = false)
        {
            string path = ScenePath(key);
            if (File.Exists(path) && !force) return null;
            if (!AssetDatabase.IsValidFolder(Root.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/Hacs/Viewer/Showcase/Places", "BakeScenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Stand(key);
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        /// <summary>Stands <paramref name="key"/>'s place in the open scene: its root.</summary>
        public static GameObject Stand(string key)
        {
            switch (key)
            {
                case "field": return Field();
                case "sarhu": return Sarhu();
                case "pyongyangtown": return Town();
                default:
                    if (Array.IndexOf(DuelKeys, key) < 0) throw new ArgumentException("not a place with a bake scene: " + key);
                    return Duel(key);
            }
        }

        private static GameObject PlaceRoot(string place)
        {
            var root = new GameObject("Place " + place);
            var p = root.AddComponent<BakePlace>();
            p.Place = place;
            p.Surface = CSharpSim.Data.T.Surface.PlaceSurface[place] ?? "";
            return root;
        }

        private static BakeFloor Floor(GameObject root, string name, double halfX, double halfZ, double atX = 0, double atZ = 0)
        {
            var go = new GameObject("Floor " + name);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3((float)atX, 0, -(float)atZ);
            var f = go.AddComponent<BakeFloor>();
            f.Name = name;
            f.HalfX = halfX;
            f.HalfZ = halfZ;
            return f;
        }

        private static GameObject Field()
        {
            GameObject root = PlaceRoot("field");
            (double halfX, double halfZ) = Levels.FoughtSize("thirty");
            BakeFloor floor = Floor(root, "main", halfX, halfZ);
            floor.Camps = BakeFlag.False;
            LieField lie = EnvLie.Of(LandPlaces.Find("field"), LieArena.Of(halfX, halfZ)) ?? throw new InvalidOperationException("the field has no lie");
            var go = new GameObject("Land (the lie)");
            go.transform.SetParent(floor.transform, false);
            go.transform.localPosition = new Vector3((float)lie.AtX, 0, -(float)lie.AtZ);
            var land = go.AddComponent<BakeHeightField>();
            land.SizeX = lie.Size[0];
            land.SizeZ = lie.Size[1];
            land.CellsX = (int)lie.Cells[0];
            land.CellsZ = (int)lie.Cells[1];
            land.Heights = (double[])lie.Heights.Clone();
            land.HasBase = true;
            land.Base = lie.Base;
            LevelFloors(root, "field");
            return root;
        }

        /// <summary>The floors after `main` of a place's scene (<see cref="FloorsOf"/>): one for each other floor its levels are fought on.</summary>
        private static void LevelFloors(GameObject root, string place)
        {
            var made = new HashSet<string> { "main" };
            foreach (var f in FloorsOf(place))
                if (made.Add(f.Floor)) FloorOf(root, place, f.Floor, f.Arena);
        }

        private static GameObject Sarhu()
        {
            GameObject root = PlaceRoot("sarhu");
            DataNode arena = ScenariosTables.Load().Tables["SCENARIOS"]["byeokjegwan"]["arena"];
            (double halfX, double halfZ) = Levels.FoughtSize("byeokjegwan");
            BakeFloor floor = Floor(root, "main", halfX, halfZ);
            DataNode list = arena["works"]["soft"];
            for (int i = 0; i < list.Count; i++)
            {
                DataNode n = list[i];
                double x0 = n["x"][0].Number(), x1 = n["x"][1].Number(), z0 = n["z"][0].Number(), z1 = n["z"][1].Number();
                var go = new GameObject("Mud " + i);
                go.transform.SetParent(floor.transform, false);
                go.transform.localPosition = new Vector3((float)((x0 + x1) / 2), 0, -(float)((z0 + z1) / 2));
                var s = go.AddComponent<BakeSoft>();
                s.HalfX = (x1 - x0) / 2;
                s.HalfZ = (z1 - z0) / 2;
                s.Depth = n["depth"].Number();
                s.Firm = n["firm"].Number();
                s.Viscosity = n["viscosity"].Number();
                s.Footing = n["footing"].Number();
                s.Surface = n["surface"].Text();
                s.Edge = n["edge"].Number();
                s.Water = n["water"].Number();
                if (n.Has("shape")) s.Shape = n["shape"].Text();
                if (n.Has("murk")) s.Murk = n["murk"].Text();
                if (n.Has("bare")) s.Bare = n["bare"].Bool() ? BakeFlag.True : BakeFlag.False;
            }
            LevelFloors(root, "sarhu");
            return root;
        }

        private static GameObject Town()
        {
            GameObject root = PlaceRoot("pyongyangtown");
            var town = new PyongyangTown(PyongyangTables.Load());
            double[] at = town.TownFightAt;
            PlaceArenaEntry arena = PlaceLevels.Arena("pyongyangtown");
            Floor(root, "main", arena.HalfX, arena.HalfZ, at[0], at[1]);
            var placed = new GameObject("Placed").transform;
            placed.SetParent(root.transform, false);
            var solids = town.Solids();
            for (int i = 0; i < solids.Count; i++)
            {
                var s = solids[i];
                BakeSolidKind kind = KindOf(s.Kind);
                double top = s.Top ?? 0, bottom;
                switch (kind)
                {
                    case BakeSolidKind.Ramp: top = Math.Max(s.From ?? 0, s.To ?? 0); break;
                    case BakeSolidKind.Stairs: top = (s.From ?? 0) + (s.Steps ?? 0) * (s.Rise ?? 0); break;
                    case BakeSolidKind.Field:
                        top = double.MinValue;
                        foreach (double h in s.Heights) top = Math.Max(top, h);
                        break;
                }
                bottom = s.Bottom ?? top - 1;
                if (top < bottom + 0.01) top = bottom + 0.01;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = (s.Id ?? s.Kind) + " " + i;
                Transform t = go.transform;
                t.SetParent(placed, false);
                // (drawn as the viewer draws the sim: z turned over, so a yaw of the sim is an Euler y of minus it)
                t.localPosition = new Vector3((float)s.At[0], (float)((bottom + top) / 2), -(float)s.At[1]);
                t.localRotation = Quaternion.Euler(0, -(float)((s.Yaw ?? 0) * 180 / Math.PI), 0);
                t.localScale = new Vector3((float)s.Size[0], (float)(top - bottom), (float)s.Size[1]);
                var m = go.AddComponent<BakeSolid>();
                m.Kind = kind;
                m.NoBottom = s.Bottom == null;
                m.From = s.From ?? 0;
                m.To = s.To ?? 0;
                m.Rise = s.Rise ?? 0;
                m.Steps = (int)(s.Steps ?? 0);
                if (s.Cells != null)
                {
                    m.CellsU = (int)s.Cells[0];
                    m.CellsV = (int)s.Cells[1];
                    m.Heights = (double[])s.Heights.Clone();
                }
                m.Id = s.Id ?? "";
                m.Style = s.Style ?? "";
                m.HasSource = true;
                m.SourceAt = new[] { s.At[0], s.At[1] };
                m.SourceSize = new[] { s.Size[0], s.Size[1] };
                m.SourceHasYaw = s.Yaw != null;
                m.SourceYaw = s.Yaw ?? 0;
                m.SourceHasTop = s.Top != null;
                m.SourceTop = s.Top ?? 0;
                m.SourceHasBottom = s.Bottom != null;
                m.SourceBottom = s.Bottom ?? 0;
            }
            return root;
        }

        private static BakeFlag Flag(bool? value) => value == null ? BakeFlag.Unset : value.Value ? BakeFlag.True : BakeFlag.False;

        /// <summary>
        /// A place's duel floor as a scene: the floor as typed from PLACE_ARENAS (half sizes, flags, drop, ride), and the ground createWorld laid under it as an exact
        /// field, the floor's own (the lie is made for this floor's size). The T0 land file (agincourt.hland) is not asked, as the game does not ask it.
        /// </summary>
        private static GameObject Duel(string key)
        {
            GameObject root = PlaceRoot(key);
            var made = new HashSet<string>();
            foreach (var f in FloorsOf(key))
                if (made.Add(f.Floor)) FloorOf(root, key, f.Floor, f.Arena);
            return root;
        }

        /// <summary>One floor of a place's scene typed from a hand-built floor: half sizes, flags, drop, ride, and the ground createWorld laid under it as the floor's own field.</summary>
        private static void FloorOf(GameObject root, string key, string name, Arena a)
        {
            if (a.Terrain != null) throw new NotSupportedException(key + " floor " + name + ": a floor with solids (not a place of this batch)");
            Works w = a.Works;
            BakeFloor floor = Floor(root, name, a.HalfX, a.HalfZ);
            floor.Ring = Flag(a.Ring);
            floor.Camps = Flag(a.Camps);
            floor.Forts = Flag(a.Forts);
            floor.Paddies = Flag(a.Paddies);
            floor.Storm = Flag(a.Storm);
            floor.Open = Flag(a.Open);
            if (a.Drop != null)
            {
                floor.HasDrop = true;
                floor.DropAt = a.Drop.At;
                floor.DropFloor = a.Drop.Floor;
                floor.DropTo = a.Drop.To;
                floor.DropReason = a.Drop.Reason;
            }
            if (a.Ride != null)
            {
                floor.HasRide = true;
                floor.RideX = (double[])a.Ride.X.Clone();
                floor.RideZ = (double[])a.Ride.Z.Clone();
                floor.RideEdge = a.Ride.Edge;
            }
            if (w?.Soft != null)
                for (int i = 0; i < w.Soft.Count; i++) SoftOf(floor.transform, "Soft " + i, w.Soft[i]);
            if (w?.Ground != null)
            {
                Transform parent = floor.transform;
                for (int i = 0; i < w.Ground.Count; i++)
                {
                    Ground g = w.Ground[i];
                    var go = new GameObject("Land (the lie)");
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = new Vector3((float)g.At[0], 0, -(float)g.At[1]);
                    var f = go.AddComponent<BakeHeightField>();
                    f.SizeX = g.Size[0];
                    f.SizeZ = g.Size[1];
                    f.CellsX = (int)g.Cells[0];
                    f.CellsZ = (int)g.Cells[1];
                    f.Heights = (double[])g.Heights.Clone();
                    f.HasBase = g.Base != null;
                    f.Base = g.Base ?? 0;
                    f.HasSourceAt = true;
                    f.SourceAtX = g.At[0];
                    f.SourceAtZ = g.At[1];
                }
            }
        }

        /// <summary>
        /// A soft area: by its preset's name where a SoftPresets preset over the same extent is the area by value (Agincourt's ploughed mud, Nagashino's ford:
        /// format v2), else as typed numbers.
        /// </summary>
        private static void SoftOf(Transform floor, string name, Soft n)
        {
            string preset = PresetOf(n);
            var go = new GameObject(name);
            go.transform.SetParent(floor, false);
            go.transform.localPosition = new Vector3((float)((n.X[0] + n.X[1]) / 2), 0, -(float)((n.Z[0] + n.Z[1]) / 2));
            var s = go.AddComponent<BakeSoft>();
            s.HalfX = (n.X[1] - n.X[0]) / 2;
            s.HalfZ = (n.Z[1] - n.Z[0]) / 2;
            s.Depth = n.Depth;
            s.Firm = n.Firm;
            s.Viscosity = n.Viscosity;
            s.Footing = n.Footing;
            s.Surface = n.Surface;
            s.Edge = n.Edge;
            s.Water = n.Water;
            if (n.Shape != null) s.Shape = n.Shape;
            if (n.Murk != null) s.Murk = n.Murk;
            if (n.Bare != null) s.Bare = n.Bare.Value ? BakeFlag.True : BakeFlag.False;
            if (preset != null) s.Preset = preset;
        }

        /// <summary>The preset that is <paramref name="n"/> by value over its own extent, or null.</summary>
        private static string PresetOf(Soft n)
        {
            SoftPresets presets = SoftPresets.Load();
            foreach (string key in presets.Names())
            {
                Soft p = presets.Of(key, n.X, n.Z);
                if (p.Depth.Equals(n.Depth) && p.Firm.Equals(n.Firm) && p.Viscosity.Equals(n.Viscosity) && p.Footing.Equals(n.Footing) && p.Surface == n.Surface
                    && p.Edge.Equals(n.Edge) && p.Water.Equals(n.Water) && p.Shape == n.Shape && p.Murk == n.Murk && p.Bare == n.Bare)
                    return key;
            }
            return null;
        }

        private static BakeSolidKind KindOf(string kind)
        {
            switch (kind)
            {
                case "wall": return BakeSolidKind.Wall;
                case "slab": return BakeSolidKind.Slab;
                case "ramp": return BakeSolidKind.Ramp;
                case "stairs": return BakeSolidKind.Stairs;
                case "field": return BakeSolidKind.Field;
                case "ceiling": return BakeSolidKind.Ceiling;
                default: throw new ArgumentException("a solid of kind " + kind + " the format does not name");
            }
        }
    }
}
