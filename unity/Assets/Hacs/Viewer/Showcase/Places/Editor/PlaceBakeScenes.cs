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
        /// batch took them: agincourt's land file (T0); the open grounds; the water places; the forts and walled towns. Not here: field, sarhu and pyongyangtown (their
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

        /// <summary>The places whose land is a T0 land file (PlaceLandTables), laid as the place's own ground in place of the lie.</summary>
        public static bool HasLandFile(string place) => PlaceLandTables.RowOf(place) != null;

        private static PlaceLandTables _lands;

        /// <summary>
        /// The hand-built duel floor of <paramref name="place"/>: createWorld's `world.arena` for sim.js createSim's call at the place (the PLACE_ARENAS object,
        /// PlaceArenas), with HACS's content (its lie), and for a place with a land file the T0 seam (WorldOptions.PlaceLand) in place of the lie. No men: the floor
        /// is made before any man is placed (physics.js:2321, arenaOnItsGround).
        /// </summary>
        public static Arena HandBuilt(string place)
        {
            var data = CSharpSim.Data;
            Tables t = data.T;
            var arenas = new PlaceArenas(ArenaSizeTables.Load(data.ReadData));
            var options = WorldContent.Load(t).Given(new WorldOptions { Seed = 1, Arena = arenas.Of(place), Place = place });
            if (HasLandFile(place))
            {
                _lands ??= new PlaceLandTables(file => File.ReadAllBytes(Path.Combine(Application.dataPath, "Hacs", "Sim", "Core", "Content", "Land", file)));
                options.PlaceLand = _lands.Of;
            }
            return global::Hacs.Sim.Engine.Sim.CreateWorld(t, new List<WorldEntry>(), options).Arena;
        }

        public static string ScenePath(string key) => Root + key + ".unity";

        /// <summary>
        /// The fought floors of the proof levels' world 0 (needs/p-bake-r.md: `thirty` at the field, `byeokjegwan` at Sarhu, `pyongyang` at its town): the floor a
        /// person types into the BakeFloor. The field's is the level's 16 x 9 widened for its armies by createSim (22.25 x 9); Sarhu's is the level's arena; the town's
        /// is the place's own (PlaceLevels' pyongyangtown, the wings' floor) at PY_TOWN_FIGHT.at.
        /// </summary>
        private const double FieldHalfX = 22.25, FieldHalfZ = 9;

        [MenuItem("Hacs/Places/Stand the proof bake scenes (new ones only)")]
        public static void BuildAll()
        {
            foreach (string key in Keys) Debug.Log("[place bake] " + key + ": " + (Build(key) ?? "exists, left as it is"));
        }

        /// <summary>-placeKeys a,b [-placeForce]: stand those proof scenes.</summary>
        public static void BuildFromArgs()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool force = Array.IndexOf(args, "-placeForce") >= 0;
            int at = Array.IndexOf(args, "-placeKeys");
            string[] keys = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : Keys;
            foreach (string key in keys) Debug.Log("[place bake] " + key + ": " + (Build(key, force) ?? "exists, left as it is"));
        }

        /// <summary>-placeKeys a,b [-placeForce]: stand those scenes (new ones only, unless forced), then bake each into the content pack (PlaceBaker.Write).</summary>
        public static void BuildAndBakeFromArgs()
        {
            BuildFromArgs();
            string[] args = Environment.GetCommandLineArgs();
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
            BakeFloor floor = Floor(root, "main", FieldHalfX, FieldHalfZ);
            floor.Camps = BakeFlag.False;
            LieField lie = EnvLie.Of(LandPlaces.Find("field"), LieArena.Of(FieldHalfX, FieldHalfZ)) ?? throw new InvalidOperationException("the field has no lie");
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
            return root;
        }

        private static GameObject Sarhu()
        {
            GameObject root = PlaceRoot("sarhu");
            DataNode arena = ScenariosTables.Load().Tables["SCENARIOS"]["byeokjegwan"]["arena"];
            BakeFloor floor = Floor(root, "main", arena["halfX"].Number(), arena["halfZ"].Number());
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
        /// field, the floor's own (the lie is made for this floor's size), or for a land file the place's own (it is the place's land, every floor's).
        /// </summary>
        private static GameObject Duel(string key)
        {
            Arena a = HandBuilt(key);
            if (a.Terrain != null) throw new NotSupportedException(key + ": a duel floor with solids (not a place of this batch)");
            Works w = a.Works;
            if (w != null && (w.Soft != null || w.Walls != null || w.Stakes != null || w.Ditches != null || w.PlaceDraws != null || w.Breach != null || w.Ladders != null || w.Gatehouse != null))
                throw new NotSupportedException(key + ": a duel floor with works other than ground");
            GameObject root = PlaceRoot(key);
            BakeFloor floor = Floor(root, "main", a.HalfX, a.HalfZ);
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
            if (w?.Ground != null)
            {
                Transform parent = HasLandFile(key) ? root.transform : floor.transform;
                for (int i = 0; i < w.Ground.Count; i++)
                {
                    Ground g = w.Ground[i];
                    var go = new GameObject(HasLandFile(key) ? "Land (" + PlaceLandTables.RowOf(key).File + ")" : "Land (the lie)");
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
            return root;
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
