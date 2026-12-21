using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Content;
using Hacs.Sim.Foundation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places.Editor
{
    /// <summary>
    /// The place baker (P-BAKE, PARITY D57; the format is unity/Docs~/lead/BAKED-PLACE.md, the sim's reader Sim/Core/Content/Places/BakedPlace*.cs is the authority).
    /// It reads a place scene, a root with BakePlace or PlaceAuthored, and writes `places/&lt;key&gt;.json` (and its chunk files) as the reader reads them:
    /// <list type="bullet">
    /// <item>Floors: each BakeFloor, in the hierarchy's order (a PlaceAuthored root without one: `main`, its land's half sizes, at the root's middle).</item>
    /// <item>Land: each Terrain as a place-level height field at its heightmap's own resolution (GetHeights is [z, x]; the position is the Terrain's corner), and
    /// each BakeHeightField as written (under a floor: the floor's own).</item>
    /// <item>Solids: each BoxCollider (world centre = TransformPoint(center), length and width = size x lossyScale), its kind and the numbers a box cannot hold
    /// from its BakeSolid; a box without one is a wall.</item>
    /// <item>Soft ground: each BakeSoft, its numbers as typed.</item>
    /// </list>
    /// <para><b>The frame.</b> The viewer draws the sim's (x, y, z) at Unity's (x, y, -z) (LandMeshes, PlaceView, the bodies: the source's axes are right handed), so
    /// a scene is drawn in that frame too, and the baker turns it back: the sim's z is minus the scene's z (relative to the root), a solid's yaw is
    /// atan2(right.z, right.x) of its transform (an Euler y of θ degrees is a yaw of -θ π / 180), and a Terrain's row j of the sim is its heightmap's row nv - j.
    /// BAKED-PLACE.md section 3 says "no flip"; that would put every wall on the far side of the floor from where the viewer draws it (needs/mac-p-bake.md).</para>
    /// <para>The text is the reader's own: the baker writes a JSON tree, reads it with <see cref="BakedPlace.Parse"/> (the reader's checks run), makes every floor
    /// with <see cref="BakedPlace.ArenaOf"/> (createTerrain's checks run), and writes with <see cref="BakedPlace.Write"/>, the canonical text. Same scene in, same
    /// bytes out: nothing random, no clock, the hierarchy's order.</para>
    /// </summary>
    public static class PlaceBaker
    {
        /// <summary>
        /// Where a box's number may lie from its BakeSolid's source number and still be that number (float rounding of a Unity transform, a turned box's lossyScale
        /// a few float steps off): <see cref="MetreTolerance"/> plus <see cref="ShareTolerance"/> of the number (a 500 m wall's length is good to about 1e-4 m).
        /// </summary>
        public const double MetreTolerance = 1e-4, ShareTolerance = 1e-6, YawTolerance = 1e-5;

        /// <summary>Whether <paramref name="baked"/> (from a box) is the source number <paramref name="source"/> within float rounding.</summary>
        public static bool WithinRounding(double baked, double source) => Math.Abs(baked - source) <= MetreTolerance + ShareTolerance * Math.Abs(source);

        public sealed class Options
        {
            /// <summary>A height field of more corners than this is written in chunk files (BAKED-PLACE.md section 8: about 513 x 513).</summary>
            public long ChunkPast = 513L * 513;
            /// <summary>Cells a chunk holds along x and z.</summary>
            public int ChunkCells = 256;
            /// <summary>Keep a BakeSolid's source numbers where its box still stands within float rounding of them (false: the boxes' own numbers only).</summary>
            public bool KeepSource = true;
        }

        /// <summary>What a bake found.</summary>
        public sealed class Report
        {
            public string Place;
            public int Floors, Terrains, HeightFields, Softs, Solids, Sourced, Moved;
            public readonly List<string> Notes = new List<string>();

            public override string ToString() =>
                Place + ": " + Floors + " floor(s), " + Terrains + " Terrain field(s), " + HeightFields + " exact field(s), " + Softs + " soft area(s), " + Solids
                + " solid(s) (" + Sourced + " at their source numbers, " + Moved + " from their boxes though they have source numbers)"
                + (Notes.Count > 0 ? "\n  " + string.Join("\n  ", Notes) : "");
        }

        // ---------------------------------------------------------------- the commands

        [MenuItem("Hacs/Places/Bake the open place scene")]
        public static void BakeOpenScene()
        {
            var report = new Report();
            BakedPlace place = Bake(FindRoot(EditorSceneManager.GetActiveScene()), new Options(), report);
            List<string> written = Write(place, DataFolder.Content());
            Debug.Log("[place bake] " + report + "\n  wrote " + string.Join(", ", written));
        }

        /// <summary>-placeScenes a.unity,b.unity [-placeOut folder]: bake each scene into the content pack (or the folder given).</summary>
        public static void BakeFromArgs()
        {
            string scenes = Argument("-placeScenes") ?? throw new ArgumentException("-placeScenes a.unity,b.unity is required");
            string outDir = Argument("-placeOut");
            DataFolder folder = outDir == null ? DataFolder.Content() : DataFolder.At(Directory.CreateDirectory(outDir).FullName);
            foreach (string path in scenes.Split(','))
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var report = new Report();
                BakedPlace place = Bake(FindRoot(scene), new Options(), report);
                List<string> written = Write(place, folder);
                Debug.Log("[place bake] " + path + ": " + report + "\n  wrote " + string.Join(", ", written));
            }
        }

        /// <summary>The scene's one place root: a root object with BakePlace or PlaceAuthored.</summary>
        public static GameObject FindRoot(UnityEngine.SceneManagement.Scene scene)
        {
            GameObject found = null;
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.GetComponent<BakePlace>() == null && go.GetComponent<PlaceAuthored>() == null) continue;
                if (found != null) throw new InvalidOperationException(scene.path + ": two place roots (" + found.name + ", " + go.name + "); a scene holds one place");
                found = go;
            }
            return found ?? throw new InvalidOperationException(scene.path + ": no place root (a root object with BakePlace or PlaceAuthored)");
        }

        /// <summary>
        /// Writes <paramref name="place"/> and its chunk files to <paramref name="folder"/>, removing chunk files of an earlier bake it no longer has; files under the
        /// project's Assets are imported, so each new one gets its .meta with a fresh guid. The paths written, in the pack.
        /// </summary>
        public static List<string> Write(BakedPlace place, DataFolder folder)
        {
            string key = BakedPlace.KeyOf(place.Place);
            var written = new List<string> { BakedPlace.PathOf(key) };
            foreach (KeyValuePair<string, string> chunk in place.ChunkTexts()) written.Add(chunk.Key);
            string assets = folder.Root == null ? null : AssetPathOf(folder.Root);
            if (folder.Root != null)
            {
                string chunks = Path.Combine(folder.Root, BakedPlace.Folder, key);
                if (Directory.Exists(chunks))
                    foreach (string file in Directory.GetFiles(chunks, "*.json"))
                    {
                        string rel = BakedPlace.Folder + "/" + key + "/" + Path.GetFileName(file);
                        if (written.Contains(rel)) continue;
                        if (assets != null) AssetDatabase.DeleteAsset(assets + "/" + rel);
                        else File.Delete(file);
                    }
            }
            place.Write(folder);
            if (assets != null)
                foreach (string rel in written) AssetDatabase.ImportAsset(assets + "/" + rel, ImportAssetOptions.ForceSynchronousImport);
            return written;
        }

        // the asset path ("Assets/...") of a folder inside the project, or null
        private static string AssetPathOf(string full)
        {
            string data = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');
            string f = Path.GetFullPath(full).Replace('\\', '/').TrimEnd('/');
            if (f == data) return "Assets";
            return f.StartsWith(data + "/", StringComparison.Ordinal) ? "Assets" + f.Substring(data.Length) : null;
        }

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        // ---------------------------------------------------------------- the bake

        /// <summary>The place under <paramref name="root"/>, read back through the sim's reader, every floor made. Throws naming the object where the scene cannot be baked.</summary>
        public static BakedPlace Bake(GameObject root, Options options = null, Report report = null)
        {
            options ??= new Options();
            report ??= new Report();
            if (root == null) throw new ArgumentNullException(nameof(root));
            Transform rt = root.transform;
            if (Quaternion.Angle(rt.rotation, Quaternion.identity) > 1e-3f || (rt.lossyScale - Vector3.one).sqrMagnitude > 1e-10f)
                throw new InvalidOperationException(Name(rt) + ": a place root is its frame; it may be moved but not turned or scaled");
            // (an authored place's floor is the sim's, or it is not baked: PlaceFloorLocker, terrain design S1)
            if (root.TryGetComponent(out PlaceAuthored authored)) PlaceFloorLocker.Check(authored);
            var bake = new Baking(root, options, report);
            bake.Walk(rt, null);
            string json = bake.Json();
            string path = BakedPlace.PathOf(BakedPlace.KeyOf(bake.PlaceName));
            // (the pack folder: a soft-ground preset reads its numbers from tables/softground.json there; chunks are cut after)
            BakedPlace place = BakedPlace.Parse(Data.ParseJson(json, path), DataFolder.Content());
            Chunk(place.Ground, options);
            foreach (KeyValuePair<string, BakedFloor> floor in place.Floors) Chunk(floor.Value.Ground, options);
            var config = CSharpSim.Data.T.Config;
            foreach (KeyValuePair<string, BakedFloor> floor in place.Floors) place.ArenaOf(floor.Key, config);
            report.Place = place.Place;
            return place;
        }

        private static void Chunk(List<BakedField> fields, Options options)
        {
            if (fields == null) return;
            foreach (BakedField f in fields)
                if ((long)(f.Cells[0] + 1) * (long)(f.Cells[1] + 1) > options.ChunkPast) f.Chunks = new[] { options.ChunkCells, options.ChunkCells };
        }

        internal static string Name(Transform t) => t.parent == null ? t.name : Name(t.parent) + "/" + t.name;

        // +0 for a zero (a scene's -0f or a mirrored 0 is no -0 of the place's)
        private static double Clean(double v) => v == 0 ? 0 : v;


        private static bool NearYaw(double a, double b) => Math.Abs(Math.IEEERemainder(a - b, 2 * Math.PI)) <= YawTolerance;

        private sealed class FloorBake
        {
            public BakeFloor Floor;
            public double X, Z;
            public readonly List<string> Ground = new List<string>(), Soft = new List<string>();
        }

        private sealed class Baking
        {
            private readonly GameObject _root;
            private readonly Options _options;
            private readonly Report _report;
            private readonly double _ox, _oy, _oz;
            private readonly PlaceAuthored _authored;
            private readonly BakePlace _place;
            private readonly List<FloorBake> _floors = new List<FloorBake>();
            private readonly Dictionary<BakeFloor, FloorBake> _floorOf = new Dictionary<BakeFloor, FloorBake>();
            private readonly List<string> _ground = new List<string>(), _soft = new List<string>(), _solids = new List<string>();
            public string PlaceName;
            // the place uses format v2 (a soft preset, a capsule)
            private bool _v2;

            public Baking(GameObject root, Options options, Report report)
            {
                _root = root;
                _options = options;
                _report = report;
                Vector3 o = root.transform.position;
                _ox = o.x;
                _oy = o.y;
                _oz = o.z;
                _place = root.GetComponent<BakePlace>();
                _authored = root.GetComponent<PlaceAuthored>();
                PlaceName = _place != null && !string.IsNullOrEmpty(_place.Place) ? _place.Place
                    : _authored != null && _authored.Land != null && !string.IsNullOrEmpty(_authored.Land.Key) ? _authored.Land.Key
                    : throw new InvalidOperationException(root.name + ": no place name (BakePlace.Place, or a PlaceAuthored land's key)");
            }

            // the place's frame: x as the scene's, z turned over (the viewer draws the sim's z as Unity's -z)
            private double X(Vector3 p) => Clean((double)p.x - _ox);
            private double Z(Vector3 p) => Clean(0.0 - ((double)p.z - _oz));
            private double Y(double y) => Clean(y - _oy);

            public void Walk(Transform t, FloorBake floor)
            {
                if (!t.gameObject.activeInHierarchy) return;
                if (t.GetComponent<BakeLookOnly>() != null) return;
                if (_authored != null && _authored.Far != null && t == _authored.Far.transform) return;
                var f = t.GetComponent<BakeFloor>();
                if (f != null && f.enabled)
                {
                    if (floor != null) throw new InvalidOperationException(Name(t) + ": a floor inside the floor " + Name(floor.Floor.transform));
                    floor = new FloorBake { Floor = f, X = X(t.position), Z = Z(t.position) };
                    _floors.Add(floor);
                    _floorOf[f] = floor;
                }
                var terrain = t.GetComponent<UnityEngine.Terrain>();
                if (terrain != null && terrain.enabled && terrain.terrainData != null)
                {
                    if (floor != null) throw new InvalidOperationException(Name(t) + ": a Terrain is the place's land; put it outside the floors (a floor's own land is a BakeHeightField)");
                    _ground.Add(TerrainField(terrain));
                    _report.Terrains++;
                }
                var field = t.GetComponent<BakeHeightField>();
                if (field != null && field.enabled)
                {
                    (floor != null ? floor.Ground : _ground).Add(ExactField(field, floor));
                    _report.HeightFields++;
                }
                var soft = t.GetComponent<BakeSoft>();
                if (soft != null && soft.enabled)
                {
                    (floor != null ? floor.Soft : _soft).Add(SoftArea(soft, floor));
                    _report.Softs++;
                }
                foreach (Collider c in t.GetComponents<Collider>())
                {
                    if (!c.enabled || c.isTrigger || c is TerrainCollider) continue;
                    if (c is CapsuleCollider capsule) _solids.Add(Capsule(capsule));
                    else if (c is BoxCollider box) _solids.Add(Solid(box));
                    else
                        throw new InvalidOperationException(Name(t) + ": a " + c.GetType().Name + " the sim cannot hold (solids are boxes and upright capsules); give it BoxColliders or a CapsuleCollider, or mark the object BakeLookOnly if bodies pass through it");
                    _report.Solids++;
                }
                for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), floor);
            }

            public string Json()
            {
                var o = new StringBuilder(1 << 16);
                // (version 2 only where the place uses what v1 cannot hold, a soft preset or a capsule: a v1 place keeps its bytes)
                o.Append("{\"version\":").Append(_v2 ? "2" : "1").Append(",\"kind\":\"place\",\"place\":").Append(Q(PlaceName));
                if (_place != null && !string.IsNullOrEmpty(_place.Surface)) o.Append(",\"surface\":").Append(Q(_place.Surface));
                o.Append(",\"floors\":{");
                if (_floors.Count == 0)
                {
                    if (_authored == null || _authored.Land == null)
                        throw new InvalidOperationException(_root.name + ": no floor (a BakeFloor; floors are authored, never taken from the scene's bounds)");
                    o.Append("\"main\":{\"at\":[0,0],\"halfX\":").Append(N(_authored.Land.HalfX)).Append(",\"halfZ\":").Append(N(_authored.Land.HalfZ)).Append('}');
                }
                var names = new HashSet<string>();
                for (int i = 0; i < _floors.Count; i++)
                {
                    FloorBake fb = _floors[i];
                    BakeFloor f = fb.Floor;
                    if (!names.Add(f.Name)) throw new InvalidOperationException(Name(f.transform) + ": a second floor named " + f.Name);
                    if (i > 0) o.Append(',');
                    o.Append(Q(f.Name)).Append(":{\"at\":[").Append(N(fb.X)).Append(',').Append(N(fb.Z)).Append("],\"halfX\":").Append(N(f.HalfX)).Append(",\"halfZ\":").Append(N(f.HalfZ));
                    Flag(o, "ring", f.Ring);
                    Flag(o, "camps", f.Camps);
                    Flag(o, "forts", f.Forts);
                    Flag(o, "paddies", f.Paddies);
                    Flag(o, "storm", f.Storm);
                    Flag(o, "open", f.Open);
                    if (f.HasDrop)
                        o.Append(",\"drop\":{\"at\":").Append(N(f.DropAt)).Append(",\"floor\":").Append(N(f.DropFloor)).Append(",\"to\":").Append(N(f.DropTo)).Append(",\"reason\":").Append(Q(f.DropReason ?? "")).Append('}');
                    if (f.HasRide) o.Append(",\"ride\":{\"x\":").Append(Ns(f.RideX)).Append(",\"z\":").Append(Ns(f.RideZ)).Append(",\"edge\":").Append(N(f.RideEdge)).Append('}');
                    if (fb.Ground.Count > 0) o.Append(",\"ground\":[").Append(string.Join(",", fb.Ground)).Append(']');
                    if (fb.Soft.Count > 0) o.Append(",\"soft\":[").Append(string.Join(",", fb.Soft)).Append(']');
                    o.Append('}');
                }
                o.Append('}');
                if (_ground.Count > 0) o.Append(",\"ground\":[").Append(string.Join(",", _ground)).Append(']');
                if (_soft.Count > 0) o.Append(",\"soft\":[").Append(string.Join(",", _soft)).Append(']');
                if (_solids.Count > 0) o.Append(",\"solids\":[").Append(string.Join(",", _solids)).Append(']');
                if (_place != null && _place.HasSea) o.Append(",\"sea\":").Append(N(_place.Sea));
                o.Append('}');
                _report.Floors = Math.Max(1, _floors.Count);
                return o.ToString();
            }

            private static void Flag(StringBuilder o, string key, BakeFlag flag)
            {
                if (flag != BakeFlag.Unset) o.Append(",\"").Append(key).Append("\":").Append(flag == BakeFlag.True ? "true" : "false");
            }

            /// <summary>A Terrain tile as a place-level field: its heightmap's corners, [z, x] read as corner (i, j) = heights[nv - j, i] (z turned over), in metres.</summary>
            private string TerrainField(UnityEngine.Terrain terrain)
            {
                var data = terrain.terrainData;
                int r = data.heightmapResolution, nu = r - 1, nv = r - 1;
                Vector3 size = data.size, corner = terrain.GetPosition();
                float[,] h = data.GetHeights(0, 0, r, r); // [z, x]
                double sy = size.y, y0 = (double)corner.y - _oy;
                var heights = new double[(long)r * r];
                for (int j = 0; j <= nv; j++)
                    for (int i = 0; i <= nu; i++) heights[i + j * (nu + 1)] = Clean(h[nv - j, i] * sy + y0);
                // the middle: the corner (min x, min z of the scene) plus half the size; the sim's z of it is minus the scene's
                double atX = Clean((double)corner.x - _ox + (double)size.x / 2), atZ = Clean(0.0 - ((double)corner.z - _oz + (double)size.z / 2));
                return "{\"at\":[" + N(atX) + "," + N(atZ) + "],\"size\":[" + N(size.x) + "," + N(size.z) + "],\"cells\":[" + nu + "," + nv + "],\"heights\":" + Ns(heights) + "}";
            }

            private string ExactField(BakeHeightField f, FloorBake floor)
            {
                long count = (long)(f.CellsX + 1) * (f.CellsZ + 1);
                if (f.CellsX < 1 || f.CellsZ < 1 || f.Heights == null || f.Heights.Length != count)
                    throw new InvalidOperationException(Name(f.transform) + ": " + (f.Heights?.Length ?? 0) + " heights for " + f.CellsX + " x " + f.CellsZ + " cells (" + count + " corners expected)");
                double x = X(f.transform.position), z = Z(f.transform.position);
                if (floor != null) { x = Clean(x - floor.X); z = Clean(z - floor.Z); }
                if (f.HasSourceAt && WithinRounding(x, f.SourceAtX) && WithinRounding(z, f.SourceAtZ)) { x = f.SourceAtX; z = f.SourceAtZ; }
                return "{\"at\":[" + N(x) + "," + N(z) + "],\"size\":[" + N(f.SizeX) + "," + N(f.SizeZ) + "],\"cells\":[" + f.CellsX + "," + f.CellsZ + "]"
                    + (f.HasBase ? ",\"base\":" + N(f.Base) : "") + ",\"heights\":" + Ns(f.Heights) + "}";
            }

            private string SoftArea(BakeSoft s, FloorBake floor)
            {
                double x = X(s.transform.position), z = Z(s.transform.position);
                if (floor != null) { x = Clean(x - floor.X); z = Clean(z - floor.Z); }
                var o = new StringBuilder();
                if (!string.IsNullOrEmpty(s.Preset))
                {
                    // (a preset's numbers are the sim's (SoftPresets); the area only is the scene's)
                    _v2 = true;
                    return o.Append("{\"preset\":").Append(Q(s.Preset)).Append(",\"x\":[").Append(N(Clean(x - s.HalfX))).Append(',').Append(N(Clean(x + s.HalfX))).Append("],\"z\":[")
                        .Append(N(Clean(z - s.HalfZ))).Append(',').Append(N(Clean(z + s.HalfZ))).Append("]}").ToString();
                }
                o.Append("{\"x\":[").Append(N(Clean(x - s.HalfX))).Append(',').Append(N(Clean(x + s.HalfX))).Append("],\"z\":[").Append(N(Clean(z - s.HalfZ))).Append(',').Append(N(Clean(z + s.HalfZ)))
                    .Append("],\"depth\":").Append(N(s.Depth)).Append(",\"firm\":").Append(N(s.Firm)).Append(",\"viscosity\":").Append(N(s.Viscosity)).Append(",\"footing\":").Append(N(s.Footing))
                    .Append(",\"surface\":").Append(Q(s.Surface ?? "")).Append(",\"edge\":").Append(N(s.Edge)).Append(",\"water\":").Append(N(s.Water));
                if (!string.IsNullOrEmpty(s.Shape)) o.Append(",\"shape\":").Append(Q(s.Shape));
                if (!string.IsNullOrEmpty(s.Murk)) o.Append(",\"murk\":").Append(Q(s.Murk));
                if (s.Bare != BakeFlag.Unset) o.Append(",\"bare\":").Append(s.Bare == BakeFlag.True ? "true" : "false");
                return o.Append('}').ToString();
            }

            /// <summary>
            /// An upright CapsuleCollider as a capsule solid (format v2): its world centre (x, z), its radius times the larger of lossyScale x and z, its top and bottom the
            /// capsule's world ends. Only a capsule standing along y on an upright transform with an even x and z scale.
            /// </summary>
            private string Capsule(CapsuleCollider c)
            {
                Transform t = c.transform;
                if (Vector3.Angle(t.up, Vector3.up) > 0.01f || c.direction != 1) throw new InvalidOperationException(Name(t) + ": a capsule solid stands upright (its direction y, its transform turned about y only)");
                Vector3 scale = t.lossyScale, centre = t.TransformPoint(c.center);
                if (Math.Abs(Math.Abs(scale.x) - Math.Abs(scale.z)) > 1e-4f * Math.Max(Math.Abs(scale.x), Math.Abs(scale.z)))
                    throw new InvalidOperationException(Name(t) + ": a capsule solid is round: its x and z scale must be the same");
                double r = Math.Abs((double)c.radius * scale.x), h = Math.Max(Math.Abs((double)c.height * scale.y), 2 * r);
                double cy = Y(centre.y);
                _v2 = true;
                var o = new StringBuilder(120);
                o.Append("{\"kind\":\"capsule\",\"at\":[").Append(N(X(centre))).Append(',').Append(N(Z(centre))).Append("],\"radius\":").Append(N(r))
                    .Append(",\"top\":").Append(N(Clean(cy + h / 2))).Append(",\"bottom\":").Append(N(Clean(cy - h / 2)));
                return o.Append('}').ToString();
            }

            /// <summary>A BoxCollider as a solid: centre (x, z) and bottom, top from the world box; length and width its size times lossyScale; yaw from its right.</summary>
            private string Solid(BoxCollider box)
            {
                Transform t = box.transform;
                if (Vector3.Angle(t.up, Vector3.up) > 0.01f) throw new InvalidOperationException(Name(t) + ": a solid stands upright (turned about y only)");
                var marker = t.GetComponent<BakeSolid>();
                BakeSolidKind kind = marker != null ? marker.Kind : BakeSolidKind.Wall;
                Vector3 centre = t.TransformPoint(box.center), scale = t.lossyScale, right = t.right;
                double length = Math.Abs((double)box.size.x * scale.x), width = Math.Abs((double)box.size.z * scale.z), height = Math.Abs((double)box.size.y * scale.y);
                double x = X(centre), z = Z(centre), cy = Y(centre.y);
                double yaw = Clean(Math.Atan2(right.z, right.x));
                double bottom = Clean(cy - height / 2), top = Clean(cy + height / 2);
                bool hasTop = kind == BakeSolidKind.Wall || kind == BakeSolidKind.Slab || kind == BakeSolidKind.Ceiling;
                bool hasBottom = marker == null || !marker.NoBottom, hasYaw = true;
                if (marker != null && marker.HasSource && _options.KeepSource)
                {
                    double[] sa = marker.SourceAt, ss = marker.SourceSize;
                    bool same = sa != null && sa.Length == 2 && ss != null && ss.Length == 2
                        && WithinRounding(x, sa[0]) && WithinRounding(z, sa[1]) && WithinRounding(length, ss[0]) && WithinRounding(width, ss[1])
                        && NearYaw(yaw, marker.SourceHasYaw ? marker.SourceYaw : 0)
                        && (!hasTop || (marker.SourceHasTop && WithinRounding(top, marker.SourceTop)))
                        && (!hasBottom || (marker.SourceHasBottom && WithinRounding(bottom, marker.SourceBottom)));
                    if (same)
                    {
                        x = sa[0];
                        z = sa[1];
                        length = ss[0];
                        width = ss[1];
                        hasYaw = marker.SourceHasYaw;
                        yaw = marker.SourceYaw;
                        top = marker.SourceTop;
                        bottom = marker.SourceBottom;
                        _report.Sourced++;
                    }
                    else
                    {
                        _report.Moved++;
                        _report.Notes.Add(Name(t) + ": moved from its source numbers; baked from its box");
                    }
                }
                var o = new StringBuilder(160);
                o.Append("{\"kind\":").Append(Q(KindName(kind))).Append(",\"at\":[").Append(N(x)).Append(',').Append(N(z)).Append("],\"size\":[").Append(N(length)).Append(',').Append(N(width)).Append(']');
                if (hasYaw) o.Append(",\"yaw\":").Append(N(yaw));
                if (hasTop) o.Append(",\"top\":").Append(N(top));
                if (hasBottom) o.Append(",\"bottom\":").Append(N(bottom));
                switch (kind)
                {
                    case BakeSolidKind.Ramp:
                        o.Append(",\"from\":").Append(N(marker.From)).Append(",\"to\":").Append(N(marker.To));
                        break;
                    case BakeSolidKind.Stairs:
                        o.Append(",\"from\":").Append(N(marker.From)).Append(",\"steps\":").Append(N(marker.Steps)).Append(",\"rise\":").Append(N(marker.Rise));
                        break;
                    case BakeSolidKind.Field:
                        o.Append(",\"cells\":[").Append(marker.CellsU).Append(',').Append(marker.CellsV).Append("],\"heights\":").Append(Ns(marker.Heights));
                        break;
                }
                if (marker != null && !string.IsNullOrEmpty(marker.Id)) o.Append(",\"id\":").Append(Q(marker.Id));
                if (marker != null && !string.IsNullOrEmpty(marker.Style)) o.Append(",\"style\":").Append(Q(marker.Style));
                return o.Append('}').ToString();
            }
        }

        internal static string KindName(BakeSolidKind kind) => kind switch
        {
            BakeSolidKind.Wall => "wall",
            BakeSolidKind.Slab => "slab",
            BakeSolidKind.Ramp => "ramp",
            BakeSolidKind.Stairs => "stairs",
            BakeSolidKind.Field => "field",
            _ => "ceiling",
        };

        private static string N(double v) => DataWrite.NumberText(v);

        private static string Q(string s) => JsJson.Quoted(s);

        private static string Ns(double[] values)
        {
            var o = new StringBuilder(values.Length * 20 + 2);
            o.Append('[');
            for (int i = 0; i < values.Length; i++)
            {
                if (i > 0) o.Append(',');
                o.Append(N(values[i]));
            }
            return o.Append(']').ToString();
        }
    }
}
