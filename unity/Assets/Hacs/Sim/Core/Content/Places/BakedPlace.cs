// A baked place (P-BAKE-R, PARITY D57; the format is unity/Docs~/lead/BAKED-PLACE.md, the contract the editor's baker writes to): a place built
// in the Unity editor and baked to the data the sim reads, a content pack file `places/<key>.json` (and its chunk files, `places/<key>/*.json`,
// where a height field is cut into chunks). The sim reads only this data: the floors a level may fight on, the land (height fields), the soft
// ground (mud, water), the solids (walls, houses, stairs) and the place's ground kind, and makes the engine's Arena of a floor from it. No
// gameplay value is decided here or by the baker: the reader takes the file's numbers exactly (Js.ParseNumber) and the engine compiles them as it
// compiles a hand-built place (Terrain.CreateTerrain for the solids, fieldworks `ground` and `soft` for the land).
//
// Frames: the place's own frame for the place-level land, soft ground and solids (metres; x, z the ground plane, y up); each floor's `at` is its
// middle in that frame, and the world a floor makes is centred there (red faces +x), so place-level parts are moved by -at as
// pyongyang.js:909-910 moves the town's solids for its fight. A floor's own land and soft ground are written in the floor's frame already.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    /// <summary>One height field of a baked place: fieldworks `ground` (corners on a regular grid), inline or cut into chunk files.</summary>
    public sealed class BakedField
    {
        /// <summary>The field's middle (x, z), m.</summary>
        public double[] At;
        /// <summary>The field's size (x, z), m.</summary>
        public double[] Size;
        /// <summary>Cells along x and z (nu, nv); the corners are (nu + 1) x (nv + 1).</summary>
        public double[] Cells;
        /// <summary>The corners' heights, m, corner (i, j) at i + j * (nu + 1).</summary>
        public double[] Heights;
        /// <summary>Ground.base: the mean the lie took off (nothing in the physics reads it); null where the field has none.</summary>
        public double? Base;
        /// <summary>Cells a chunk holds along x and z where the file cuts the heights into chunk files; null where they are inline.</summary>
        public int[] Chunks;

        internal int Nu => (int)Cells[0];
        internal int Nv => (int)Cells[1];
    }

    /// <summary>A fought area a baked place offers: the engine's Arena's own fields, its middle in the place, and land or soft ground of its own.</summary>
    public sealed class BakedFloor
    {
        public string Name;
        /// <summary>The floor's middle (x, z) in the place's frame, m: the world's origin.</summary>
        public double[] At = { 0, 0 };
        public double HalfX;
        public double HalfZ;
        public bool? Ring;
        public bool? Camps;
        public bool? Forts;
        public bool? Paddies;
        public bool? Storm;
        public bool? Open;
        public Drop Drop;
        public ArenaRide Ride;
        /// <summary>The floor's own height fields, in the floor's frame; null: the place's (moved by -At).</summary>
        public List<BakedField> Ground;
        /// <summary>The floor's own soft ground, in the floor's frame; null: the place's (moved by -At).</summary>
        public List<Soft> Soft;
        /// <summary>The preset name of each of the floor's soft areas (parallel to <see cref="Soft"/>; null at an area whose numbers are the file's); null: none uses a preset.</summary>
        public List<string> SoftNames;
    }

    /// <summary>A baked place file read: its floors, land, soft ground, solids and ground kind; <see cref="ArenaOf"/> makes a floor's Arena.</summary>
    public sealed partial class BakedPlace
    {
        /// <summary>The format's version (BAKED-PLACE.md); a file of another is refused.</summary>
        public const int Version = 1;

        /// <summary>
        /// Format version 2 (BAKED-PLACE.md section 10): version 1 and, in a soft area, a `preset` name the sim fills the numbers of
        /// (SoftPresets), and, as a solid, a `capsule` held as its bounding box. A place file is written as 2 only where it uses one of them.
        /// </summary>
        public const int Version2 = 2;

        /// <summary>The preset name of each of the place's soft areas (parallel to <see cref="Soft"/>; null at an area whose numbers are the file's); null: none uses a preset.</summary>
        public List<string> SoftNames;
        /// <summary>The radius of each of the place's solids that is a capsule (parallel to <see cref="Solids"/>, its box the capsule's bounding shape); null at a box; the list null: no capsule.</summary>
        public List<double?> SolidRadius;

        /// <summary>A place file's `kind`; a chunk file's is <see cref="ChunkKind"/>.</summary>
        public const string Kind = "place";
        public const string ChunkKind = "place-chunk";

        /// <summary>The pack's folder of baked places.</summary>
        public const string Folder = "places";

        /// <summary>The name the game knows the place by (a world's `place`: field, pyongyangtown, coastFort); its file's key is <see cref="KeyOf"/> it.</summary>
        public string Place;
        /// <summary>The ground's kind under foot where nothing else says (surface.js PLACE_SURFACE's value: grass, earth, sand, stone ...); null: none.</summary>
        public string Surface;
        /// <summary>The place's height fields, in its frame; null: none.</summary>
        public List<BakedField> Ground;
        /// <summary>The place's soft ground (mud, water), in its frame; null: none.</summary>
        public List<Soft> Soft;
        /// <summary>The place's solids as terrain.js createTerrain takes them, in its frame; null: none.</summary>
        public List<SolidSpec> Solids;
        /// <summary>The terrain's sea level, m (createTerrain's `sea`); -Infinity: no sea.</summary>
        public double Sea = double.NegativeInfinity;
        /// <summary>The fought areas, in the file's order; the first is the place's default.</summary>
        public readonly OrderedMap<string, BakedFloor> Floors = new OrderedMap<string, BakedFloor>();

        // Each floor's Arena, made once: the same object every time it is asked (as the source makes a place's floor once).
        private readonly OrderedMap<string, Arena> _made = new OrderedMap<string, Arena>();

        /// <summary>The path of the place <paramref name="key"/>'s file in the pack.</summary>
        public static string PathOf(string key) => Folder + "/" + CheckedKey(key) + ".json";

        /// <summary>The keys of the pack's baked places (the folder's files, sorted ordinal).</summary>
        public static List<string> Keys(DataFolder folder)
        {
            List<string> names = folder.List(Folder);
            var keys = new List<string>(names.Count);
            for (int i = 0; i < names.Count; i++) keys.Add(CheckedKey(names[i].Substring(0, names[i].Length - ".json".Length)));
            return keys;
        }

        /// <summary>The place <paramref name="key"/> read from <paramref name="folder"/> (its chunk files too).</summary>
        public static BakedPlace Read(DataFolder folder, string key)
        {
            string path = PathOf(key);
            BakedPlace place = Parse(Data.ParseJson(folder.Read(path), path), folder);
            if (KeyOf(place.Place) != key) throw new FormatException(path + ": place is \"" + place.Place + "\", whose file is " + PathOf(KeyOf(place.Place)));
            return place;
        }

        /// <summary>The place the game names <paramref name="place"/>, read from <paramref name="folder"/>; null where the pack holds no baked file of it.</summary>
        public static BakedPlace Of(DataFolder folder, string place)
        {
            string key = KeyOf(place);
            return folder.Has(PathOf(key)) ? Read(folder, key) : null;
        }

        /// <summary>The name of the first floor (the place's default).</summary>
        public string DefaultFloor
        {
            get
            {
                foreach (KeyValuePair<string, BakedFloor> floor in Floors) return floor.Key; // js-for-of
                throw new InvalidOperationException(Place + ": no floor");
            }
        }

        /// <summary>
        /// The engine's Arena of the floor <paramref name="floor"/>: its half sizes and flags, fieldworks `ground` and `soft` (the floor's own, or
        /// the place's moved by -at), and the place's solids moved by -at and compiled by createTerrain with <paramref name="config"/>'s grid. Made
        /// once a floor: the same object every call after (a world's terrain queries stamp it, as they stamp a hand-built place's).
        /// </summary>
        public Arena ArenaOf(string floor, Config config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (_made.TryGetValue(floor, out Arena made)) return made;
            Arena arena = Make(floor, config, null, null);
            _made[floor] = arena;
            return arena;
        }

        /// <summary>Whether laying <paramref name="own"/>, a level's own works, on the floor <paramref name="floor"/> adds anything to the floor itself (<see cref="ArenaOf(string, Config, Works)"/>).</summary>
        public bool LaysOn(string floor, Works own)
        {
            if (own == null) return false;
            if (own.Walls != null || own.Stakes != null || own.Ditches != null || own.PlaceDraws != null || own.Breach != null || own.Ladders != null || own.Gatehouse != null) return true;
            BakedFloor f = Floors[floor];
            bool ground = f.Ground != null || Ground != null, soft = f.Soft != null || Soft != null;
            return (own.Ground != null && !ground) || (own.Soft != null && !soft);
        }

        /// <summary>
        /// The floor <paramref name="floor"/> with a level's own works laid on it (BAKED-PLACE.md section 9, the seam): the floor's land, soft
        /// ground, solids, flags, drop and ride, and the level's <paramref name="own"/> works (walls, stakes, ditches, placeDraws, breach, ladders,
        /// gatehouse) as the hand-built level holds them (the same objects). Where the floor holds ground or soft ground, that is the floor's; where
        /// it holds none, the level's own stay. A new Arena (the floor's own object is shared and stays whole) sharing the floor's compiled terrain;
        /// the floor's own object where the level lays nothing (<see cref="LaysOn"/>). Not remembered here: the caller keeps it a level.
        /// </summary>
        public Arena ArenaOf(string floor, Config config, Works own)
        {
            Arena whole = ArenaOf(floor, config);
            if (!LaysOn(floor, own)) return whole;
            return Make(floor, config, own, whole.Terrain);
        }

        private Arena Make(string floor, Config config, Works own, TerrainData terrain)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (!Floors.TryGetValue(floor, out BakedFloor f)) throw new ArgumentException(Place + " has no floor " + floor);
            double ax = f.At[0], az = f.At[1];
            // Made as the levels' arenas are read (PackReaders.ArenaOf, LevelWorld.ArenaOf): a key log, each key logged as it is written,
            // in the format's order (the census' order of Arena's keys).
            var arena = new Arena();
            arena.JsKeysFrom();
            arena.HalfX = f.HalfX;
            arena.JsSet("halfX");
            arena.HalfZ = f.HalfZ;
            arena.JsSet("halfZ");
            if (f.Ring != null) { arena.Ring = f.Ring.Value; arena.JsSet("ring"); }
            List<Ground> ground = f.Ground != null ? GroundOf(f.Ground, 0, 0, false) : Ground != null ? GroundOf(Ground, ax, az, true) : null;
            List<Soft> soft = f.Soft != null ? SoftOf(f.Soft, 0, 0, false) : Soft != null ? SoftOf(Soft, ax, az, true) : null;
            if (own != null)
            {
                // The level's works on the floor: the floor's ground and soft where it holds any, else the level's own; the rest the level's.
                arena.Works = new Works
                {
                    Ground = ground ?? own.Ground, Soft = soft ?? own.Soft, Walls = own.Walls, Stakes = own.Stakes, Ditches = own.Ditches, PlaceDraws = own.PlaceDraws,
                    Breach = own.Breach, Ladders = own.Ladders, Gatehouse = own.Gatehouse,
                };
                arena.JsSet("works");
            }
            else if (ground != null || soft != null) { arena.Works = new Works { Ground = ground, Soft = soft }; arena.JsSet("works"); }
            if (f.Camps != null) { arena.Camps = f.Camps.Value; arena.JsSet("camps"); }
            if (f.Forts != null) { arena.Forts = f.Forts.Value; arena.JsSet("forts"); }
            if (f.Paddies != null) { arena.Paddies = f.Paddies.Value; arena.JsSet("paddies"); }
            if (f.Storm != null) { arena.Storm = f.Storm.Value; arena.JsSet("storm"); }
            if (Solids != null)
            {
                if (terrain == null)
                {
                    var moved = new List<SolidSpec>(Solids.Count);
                    for (int i = 0; i < Solids.Count; i++) moved.Add(MovedSolid(Solids[i], ax, az));
                    terrain = Terrain.CreateTerrain(config, moved, Sea);
                }
                arena.Terrain = terrain;
                arena.JsSet("terrain");
            }
            if (f.Drop != null) { arena.Drop = new Drop { At = f.Drop.At, Floor = f.Drop.Floor, To = f.Drop.To, Reason = f.Drop.Reason }; arena.JsSet("drop"); }
            if (f.Open != null) { arena.Open = f.Open.Value; arena.JsSet("open"); }
            if (f.Ride != null) { arena.Ride = new ArenaRide { X = (double[])f.Ride.X.Clone(), Z = (double[])f.Ride.Z.Clone(), Edge = f.Ride.Edge }; arena.JsSet("ride"); }
            return arena;
        }

        /// <summary>The place's solid moved to a floor: `{ ...solid, at: [solid.at[0] - x, solid.at[1] - z] }` (pyongyang.js:909-910).</summary>
        internal static SolidSpec MovedSolid(SolidSpec s, double x, double z) => new SolidSpec
        {
            Kind = s.Kind, At = s.At == null ? null : new[] { s.At[0] - x, s.At[1] - z }, Size = Copy(s.Size), Yaw = s.Yaw, Top = s.Top, Bottom = s.Bottom,
            From = s.From, To = s.To, Steps = s.Steps, Rise = s.Rise, Cells = Copy(s.Cells), Heights = Copy(s.Heights), Id = s.Id, Style = s.Style,
        };

        private static List<Ground> GroundOf(List<BakedField> fields, double x, double z, bool move)
        {
            var list = new List<Ground>(fields.Count);
            for (int i = 0; i < fields.Count; i++)
            {
                BakedField f = fields[i];
                var g = new Ground
                {
                    At = move ? new[] { f.At[0] - x, f.At[1] - z } : Copy(f.At),
                    Size = Copy(f.Size),
                    Cells = Copy(f.Cells),
                    Heights = Copy(f.Heights),
                };
                if (f.Base != null) g.Base = f.Base;
                list.Add(g);
            }
            return list;
        }

        private static List<Soft> SoftOf(List<Soft> areas, double x, double z, bool move)
        {
            var list = new List<Soft>(areas.Count);
            for (int i = 0; i < areas.Count; i++)
            {
                Soft s = areas[i];
                list.Add(SoftAt(move ? Moved(s.X, x) : Copy(s.X), move ? Moved(s.Z, z) : Copy(s.Z), s.Depth, s.Firm, s.Viscosity, s.Footing, s.Surface, s.Edge, s.Water,
                    s.Shape, s.Murk, s.Bare, s.Worked));
            }
            return list;
        }

        /// <summary>A soft area made with its own key log, each key logged as it is written (PackReaders' SoftOf); shape, murk and bare only where given.</summary>
        internal static Soft SoftAt(double[] x, double[] z, double depth, double firm, double viscosity, double footing, string surface, double edge, double water,
            string shape, string murk, bool? bare, double? worked = null)
        {
            var soft = new Soft();
            soft.JsKeysFrom();
            soft.X = x;
            soft.JsSet("x");
            soft.Z = z;
            soft.JsSet("z");
            soft.Depth = depth;
            soft.JsSet("depth");
            soft.Firm = firm;
            soft.JsSet("firm");
            soft.Viscosity = viscosity;
            soft.JsSet("viscosity");
            soft.Footing = footing;
            soft.JsSet("footing");
            soft.Surface = surface;
            soft.JsSet("surface");
            soft.Edge = edge;
            soft.JsSet("edge");
            soft.Water = water;
            soft.JsSet("water");
            if (shape != null) { soft.Shape = shape; soft.JsSet("shape"); }
            if (murk != null) { soft.Murk = murk; soft.JsSet("murk"); }
            if (bare != null) { soft.Bare = bare.Value; soft.JsSet("bare"); }
            if (worked != null) { soft.Worked = worked.Value; soft.JsSet("worked"); }
            return soft;
        }

        private static double[] Moved(double[] values, double by)
        {
            var moved = new double[values.Length];
            for (int i = 0; i < values.Length; i++) moved[i] = values[i] - by;
            return moved;
        }

        internal static double[] Copy(double[] values) => values == null ? null : (double[])values.Clone();

        /// <summary>
        /// The file key of the place the game names <paramref name="place"/>: its name with each capital written `-` and its small letter
        /// (coastFort: coast-fort), as a file name may hold no capitals (NTFS folds case). A name of other than letters and digits is refused.
        /// </summary>
        public static string KeyOf(string place)
        {
            if (string.IsNullOrEmpty(place) || !(place[0] >= 'a' && place[0] <= 'z')) throw new ArgumentException("a place's name starts with a small letter: " + place);
            string key = "";
            for (int i = 0; i < place.Length; i++)
            {
                char c = place[i];
                if (c >= 'A' && c <= 'Z') key += "-" + (char)(c - 'A' + 'a');
                else if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) key += c;
                else throw new ArgumentException("a place's name is letters and digits: " + place);
            }
            return key;
        }

        /// <summary>A place file's key: small letters, digits, '-' and '_' after a small letter (no capitals: NTFS folds case).</summary>
        internal static string CheckedKey(string key)
        {
            if (string.IsNullOrEmpty(key) || !(key[0] >= 'a' && key[0] <= 'z')) throw new ArgumentException("a baked place's key starts with a small letter: " + key);
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                bool plain = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_';
                if (!plain) throw new ArgumentException("a baked place's key is small letters, digits, '-' and '_' (no capitals): " + key);
            }
            return key;
        }
    }
}
