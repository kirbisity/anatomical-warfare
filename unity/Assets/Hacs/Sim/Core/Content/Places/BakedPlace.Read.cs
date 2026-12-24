// The baked place file's reader (BAKED-PLACE.md sections 2-4): strict, as a contract between two machines is. Every key is one the format
// names (an unknown key fails the load, naming its path: a baker cannot add a meaning the sim would drop), every number is the file's
// double exactly (Data.Parse: Js.ParseNumber), and a height field's corners must be whole: inline, or every chunk file present, of the
// right size, and equal to its neighbour on the edge they share.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    public sealed partial class BakedPlace
    {
        // Each object's keys, comma-delimited (consts: content holds no static state).
        private const string RootKeys = ",version,kind,place,surface,floors,ground,soft,solids,sea,";
        private const string FloorKeys = ",at,halfX,halfZ,ring,camps,forts,paddies,storm,open,drop,ride,ground,soft,";
        private const string FieldKeys = ",at,size,cells,base,heights,chunks,";
        private const string SoftKeys = ",x,z,depth,firm,viscosity,footing,surface,edge,water,shape,murk,bare,worked,";
        private const string SolidKeys = ",kind,at,size,yaw,top,bottom,from,to,steps,rise,cells,heights,id,style,";
        private const string PresetKeys = ",preset,x,z,";
        private const string CapsuleKeys = ",kind,at,radius,top,bottom,id,style,";
        private const string DropKeys = ",at,floor,to,reason,";
        private const string RideKeys = ",x,z,edge,";
        private const string ChunkKeys = ",version,kind,place,field,from,corners,heights,";

        /// <summary>
        /// A place file's root node (Data.ParseJson: version 1 or 2) read; <paramref name="chunks"/> is the folder its chunk files are read from (null: a
        /// field written in chunks fails, naming it).
        /// </summary>
        public static BakedPlace Parse(DataNode root, DataFolder chunks)
        {
            Only(root, RootKeys);
            int version = root["version"].Int();
            if (version != Version && version != Version2) throw new FormatException(root.Path + ": version " + version + ", this reads " + Version + " and " + Version2);
            if (root["kind"].Text() != Kind) throw new FormatException(root.Path + ".kind is \"" + root["kind"].Text() + "\", not \"" + Kind + "\"");
            var place = new BakedPlace { Place = root["place"].Text() };
            string key = KeyOf(place.Place);
            var presets = new PresetSource(chunks);
            if (root.Has("surface")) place.Surface = root["surface"].Text();
            if (root.Has("ground")) place.Ground = Fields(root["ground"], key, "ground", place.Place, chunks);
            if (root.Has("soft")) place.Soft = Softs(root["soft"], presets, version, out place.SoftNames);
            if (root.Has("solids"))
            {
                DataNode list = root["solids"];
                place.Solids = new List<SolidSpec>(list.Count);
                for (int i = 0; i < list.Count; i++)
                {
                    double? radius;
                    place.Solids.Add(SolidOf(list[i], version, out radius));
                    if (radius != null && place.SolidRadius == null)
                    {
                        place.SolidRadius = new List<double?>(list.Count);
                        for (int k = 0; k < i; k++) place.SolidRadius.Add(null);
                    }
                    if (place.SolidRadius != null) place.SolidRadius.Add(radius);
                }
            }
            if (root.Has("sea")) place.Sea = root["sea"].Number();
            DataNode floors = root["floors"];
            if (floors.Count == 0) throw new FormatException(floors.Path + ": a place offers at least one floor");
            foreach (KeyValuePair<string, DataNode> member in floors.Members) // js-for-of (the file's order: the first is the default)
            {
                CheckedKey(member.Key);
                place.Floors[member.Key] = FloorOf(member.Key, member.Value, key, place.Place, chunks, presets, version);
            }
            return place;
        }

        /// <summary>The soft-ground presets of the pack, read when the first preset area asks (a place with none needs no table).</summary>
        private sealed class PresetSource
        {
            private readonly DataFolder _folder;
            private SoftPresets _read;

            public PresetSource(DataFolder folder)
            {
                _folder = folder;
            }

            public SoftPresets Get(DataNode at)
            {
                if (_folder == null) throw new FormatException(at.Path + ": a soft-ground preset needs the pack's folder to read " + SoftPresets.File + " from");
                return _read ??= SoftPresets.From(_folder);
            }
        }

        private static BakedFloor FloorOf(string name, DataNode n, string key, string placeName, DataFolder chunks, PresetSource presets, int version)
        {
            Only(n, FloorKeys);
            var f = new BakedFloor { Name = name, At = Pair(n["at"]), HalfX = n["halfX"].Number(), HalfZ = n["halfZ"].Number() };
            if (!(f.HalfX > 0) || !(f.HalfZ > 0)) throw new FormatException(n.Path + ": halfX and halfZ must be positive");
            if (n.Has("ring")) f.Ring = n["ring"].Bool();
            if (n.Has("camps")) f.Camps = n["camps"].Bool();
            if (n.Has("forts")) f.Forts = n["forts"].Bool();
            if (n.Has("paddies")) f.Paddies = n["paddies"].Bool();
            if (n.Has("storm")) f.Storm = n["storm"].Bool();
            if (n.Has("open")) f.Open = n["open"].Bool();
            if (n.Has("drop"))
            {
                DataNode d = n["drop"];
                Only(d, DropKeys);
                f.Drop = new Drop { At = d["at"].Number(), Floor = d["floor"].Number(), To = d["to"].Number(), Reason = d["reason"].Text() };
            }
            if (n.Has("ride"))
            {
                DataNode r = n["ride"];
                Only(r, RideKeys);
                f.Ride = new ArenaRide { X = Numbers(r["x"]), Z = Numbers(r["z"]), Edge = r["edge"].Number() };
            }
            if (n.Has("ground")) f.Ground = Fields(n["ground"], key, name + "-ground", placeName, chunks);
            if (n.Has("soft")) f.Soft = Softs(n["soft"], presets, version, out f.SoftNames);
            return f;
        }

        private static List<BakedField> Fields(DataNode list, string key, string stem, string placeName, DataFolder chunks)
        {
            var fields = new List<BakedField>(list.Count);
            for (int k = 0; k < list.Count; k++) fields.Add(FieldOf(list[k], key, stem + k, placeName, chunks));
            return fields;
        }

        private static BakedField FieldOf(DataNode n, string key, string name, string placeName, DataFolder chunks)
        {
            Only(n, FieldKeys);
            var f = new BakedField { At = Pair(n["at"]), Size = Pair(n["size"]), Cells = Pair(n["cells"]) };
            if (!(f.Size[0] > 0) || !(f.Size[1] > 0)) throw new FormatException(n.Path + ".size must be positive");
            for (int a = 0; a < 2; a++)
                if (!(f.Cells[a] >= 1) || f.Cells[a] != Math.Floor(f.Cells[a]) || f.Cells[a] > int.MaxValue / 4) throw new FormatException(n.Path + ".cells must be whole numbers from 1");
            if (n.Has("base")) f.Base = n["base"].Number();
            long count = (long)(f.Nu + 1) * (f.Nv + 1);
            if (n.Has("heights") == n.Has("chunks")) throw new FormatException(n.Path + ": a field holds its heights or names its chunks, one of the two");
            if (n.Has("heights"))
            {
                f.Heights = Numbers(n["heights"]);
                if (f.Heights.Length != count) throw new FormatException(n.Path + ".heights: " + f.Heights.Length + " corners, " + count + " expected ((cells + 1) squared)");
                return f;
            }
            DataNode c = n["chunks"];
            if (c.Count != 2) throw new FormatException(c.Path + ": two whole numbers from 1 (cells a chunk holds along x and z)");
            f.Chunks = new[] { c[0].Int(), c[1].Int() };
            if (f.Chunks[0] < 1 || f.Chunks[1] < 1) throw new FormatException(c.Path + ": two whole numbers from 1 (cells a chunk holds along x and z)");
            if (chunks == null) throw new FormatException(n.Path + " is in chunk files, and no folder was given to read them from");
            f.Heights = new double[count];
            var set = new bool[count];
            int row = f.Nu + 1;
            for (int cj = 0; cj * f.Chunks[1] < f.Nv; cj++)
            {
                for (int ci = 0; ci * f.Chunks[0] < f.Nu; ci++)
                {
                    string path = ChunkPath(key, name, ci, cj);
                    DataNode chunk = chunks.Parse(path);
                    Only(chunk, ChunkKeys);
                    if (chunk["kind"].Text() != ChunkKind || chunk["place"].Text() != placeName || chunk["field"].Text() != name)
                        throw new FormatException(path + ": not the chunk of " + placeName + " " + name);
                    int i0 = ci * f.Chunks[0], j0 = cj * f.Chunks[1];
                    int ni = (int)Js.Min(f.Chunks[0], f.Nu - i0) + 1, nj = (int)Js.Min(f.Chunks[1], f.Nv - j0) + 1;
                    DataNode from = chunk["from"], corners = chunk["corners"];
                    if (from[0].Int() != i0 || from[1].Int() != j0 || corners[0].Int() != ni || corners[1].Int() != nj)
                        throw new FormatException(path + ": from and corners must be [" + i0 + ", " + j0 + "] and [" + ni + ", " + nj + "]");
                    double[] heights = Numbers(chunk["heights"]);
                    if (heights.Length != ni * nj) throw new FormatException(path + ".heights: " + heights.Length + " corners, " + (ni * nj) + " expected");
                    for (int j = 0; j < nj; j++)
                    {
                        for (int i = 0; i < ni; i++)
                        {
                            long at = (i0 + i) + (long)(j0 + j) * row;
                            double h = heights[i + j * ni];
                            if (set[at] && BitConverter.DoubleToInt64Bits(f.Heights[at]) != BitConverter.DoubleToInt64Bits(h))
                                throw new FormatException(path + ": corner (" + (i0 + i) + ", " + (j0 + j) + ") is " + h + " here and " + f.Heights[at] + " in the chunk beside");
                            f.Heights[at] = h;
                            set[at] = true;
                        }
                    }
                }
            }
            return f;
        }

        /// <summary>A height field's chunk file: `places/&lt;key&gt;/&lt;field&gt;-&lt;ci&gt;-&lt;cj&gt;.json` (ci along x, cj along z).</summary>
        public static string ChunkPath(string key, string field, int ci, int cj) =>
            Folder + "/" + CheckedKey(key) + "/" + field + "-" + Js.NumberToString(ci) + "-" + Js.NumberToString(cj) + ".json";

        private static List<Soft> Softs(DataNode list, PresetSource presets, int version, out List<string> names)
        {
            var areas = new List<Soft>(list.Count);
            names = null;
            for (int i = 0; i < list.Count; i++)
            {
                DataNode n = list[i];
                if (n.Has("preset"))
                {
                    // (v2) a sim-owned preset over the area: the sim's numbers, none of the file's.
                    if (version < Version2) throw new FormatException(n.Path + ".preset: a soft-ground preset is of format version " + Version2);
                    Only(n, PresetKeys);
                    if (names == null)
                    {
                        names = new List<string>(list.Count);
                        for (int k = 0; k < i; k++) names.Add(null);
                    }
                    names.Add(n["preset"].Text());
                    areas.Add(presets.Get(n).Of(n["preset"].Text(), Pair(n["x"]), Pair(n["z"])));
                    continue;
                }
                if (names != null) names.Add(null);
                Only(n, SoftKeys);
                areas.Add(SoftAt(Numbers(n["x"]), Numbers(n["z"]), n["depth"].Number(), n["firm"].Number(), n["viscosity"].Number(), n["footing"].Number(),
                    n["surface"].Text(), n["edge"].Number(), n["water"].Number(), n.Has("shape") ? n["shape"].Text() : null, n.Has("murk") ? n["murk"].Text() : null,
                    n.Has("bare") ? n["bare"].Bool() : (bool?)null, n.Has("worked") ? n["worked"].Number() : (double?)null));
            }
            return areas;
        }

        /// <summary>A solid as createTerrain takes it; createTerrain checks its kind and arrays as the source does.</summary>
        private static SolidSpec SolidOf(DataNode n, int version, out double? radius)
        {
            radius = null;
            if (n.Has("kind") && n["kind"].Text() == "capsule")
            {
                // (v2) a capsule is held as its bounding shape: an upright wall of the square 2r x 2r about its axis, between its ends.
                if (version < Version2) throw new FormatException(n.Path + ".kind: \"capsule\" is of format version " + Version2);
                Only(n, CapsuleKeys);
                double r = n["radius"].Number();
                if (!(r > 0)) throw new FormatException(n.Path + ".radius must be positive");
                radius = r;
                var capsule = new SolidSpec { Kind = "wall", At = Pair(n["at"]), Size = new[] { 2 * r, 2 * r }, Top = n["top"].Number() };
                if (n.Has("bottom")) capsule.Bottom = n["bottom"].Number();
                if (n.Has("id")) capsule.Id = n["id"].Text();
                if (n.Has("style")) capsule.Style = n["style"].Text();
                return capsule;
            }
            Only(n, SolidKeys);
            var s = new SolidSpec { Kind = n["kind"].Text() };
            if (n.Has("at")) s.At = Numbers(n["at"]);
            if (n.Has("size")) s.Size = Numbers(n["size"]);
            if (n.Has("yaw")) s.Yaw = n["yaw"].Number();
            if (n.Has("top")) s.Top = n["top"].Number();
            if (n.Has("bottom")) s.Bottom = n["bottom"].Number();
            if (n.Has("from")) s.From = n["from"].Number();
            if (n.Has("to")) s.To = n["to"].Number();
            if (n.Has("steps")) s.Steps = n["steps"].Number();
            if (n.Has("rise")) s.Rise = n["rise"].Number();
            if (n.Has("cells")) s.Cells = Numbers(n["cells"]);
            if (n.Has("heights")) s.Heights = Numbers(n["heights"]);
            if (n.Has("id")) s.Id = n["id"].Text();
            if (n.Has("style")) s.Style = n["style"].Text();
            return s;
        }

        private static void Only(DataNode n, string keys)
        {
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
                if (member.Key.IndexOf(',') >= 0 || keys.IndexOf("," + member.Key + ",", StringComparison.Ordinal) < 0) throw new FormatException(n.Path + "." + member.Key + ": not a key of the baked place format (BAKED-PLACE.md)");
        }

        private static double[] Pair(DataNode n)
        {
            double[] pair = Numbers(n);
            if (pair.Length != 2) throw new FormatException(n.Path + ": two numbers (x, z)");
            return pair;
        }

        private static double[] Numbers(DataNode list)
        {
            var items = new double[list.Count];
            for (int i = 0; i < items.Length; i++) items[i] = list[i].Number();
            return items;
        }
    }
}
