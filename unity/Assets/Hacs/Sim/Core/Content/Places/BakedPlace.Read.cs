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
        private static readonly string[] RootKeys = { "version", "kind", "place", "surface", "floors", "ground", "soft", "solids", "sea" };
        private static readonly string[] FloorKeys = { "at", "halfX", "halfZ", "ring", "camps", "forts", "paddies", "storm", "open", "drop", "ride", "ground", "soft" };
        private static readonly string[] FieldKeys = { "at", "size", "cells", "base", "heights", "chunks" };
        private static readonly string[] SoftKeys = { "x", "z", "depth", "firm", "viscosity", "footing", "surface", "edge", "water", "shape", "murk", "bare" };
        private static readonly string[] SolidKeys = { "kind", "at", "size", "yaw", "top", "bottom", "from", "to", "steps", "rise", "cells", "heights", "id", "style" };
        private static readonly string[] DropKeys = { "at", "floor", "to", "reason" };
        private static readonly string[] RideKeys = { "x", "z", "edge" };
        private static readonly string[] ChunkKeys = { "version", "kind", "place", "field", "from", "corners", "heights" };

        /// <summary>
        /// A place file's root node (Data.Parse: version 1) read; <paramref name="chunks"/> is the folder its chunk files are read from (null: a
        /// field written in chunks fails, naming it).
        /// </summary>
        public static BakedPlace Parse(DataNode root, DataFolder chunks)
        {
            Only(root, RootKeys);
            if (root["version"].Int() != Version) throw new FormatException(root.Path + ": version " + root["version"].Int() + ", this reads " + Version);
            if (root["kind"].Text() != Kind) throw new FormatException(root.Path + ".kind is \"" + root["kind"].Text() + "\", not \"" + Kind + "\"");
            var place = new BakedPlace { Place = root["place"].Text() };
            string key = KeyOf(place.Place);
            if (root.Has("surface")) place.Surface = root["surface"].Text();
            if (root.Has("ground")) place.Ground = Fields(root["ground"], key, "ground", place.Place, chunks);
            if (root.Has("soft")) place.Soft = Softs(root["soft"]);
            if (root.Has("solids"))
            {
                DataNode list = root["solids"];
                place.Solids = new List<SolidSpec>(list.Count);
                for (int i = 0; i < list.Count; i++) place.Solids.Add(SolidOf(list[i]));
            }
            if (root.Has("sea")) place.Sea = root["sea"].Number();
            DataNode floors = root["floors"];
            if (floors.Count == 0) throw new FormatException(floors.Path + ": a place offers at least one floor");
            foreach (KeyValuePair<string, DataNode> member in floors.Members) // js-for-of (the file's order: the first is the default)
            {
                CheckedKey(member.Key);
                place.Floors[member.Key] = FloorOf(member.Key, member.Value, key, place.Place, chunks);
            }
            return place;
        }

        private static BakedFloor FloorOf(string name, DataNode n, string key, string placeName, DataFolder chunks)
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
            if (n.Has("soft")) f.Soft = Softs(n["soft"]);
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
                    int ni = Math.Min(f.Chunks[0], f.Nu - i0) + 1, nj = Math.Min(f.Chunks[1], f.Nv - j0) + 1;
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
            Folder + "/" + CheckedKey(key) + "/" + field + "-" + ci.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" + cj.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".json";

        private static List<Soft> Softs(DataNode list)
        {
            var areas = new List<Soft>(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                DataNode n = list[i];
                Only(n, SoftKeys);
                var s = new Soft
                {
                    X = Numbers(n["x"]), Z = Numbers(n["z"]), Depth = n["depth"].Number(), Firm = n["firm"].Number(), Viscosity = n["viscosity"].Number(),
                    Footing = n["footing"].Number(), Surface = n["surface"].Text(), Edge = n["edge"].Number(), Water = n["water"].Number(),
                };
                if (n.Has("shape")) s.Shape = n["shape"].Text();
                if (n.Has("murk")) s.Murk = n["murk"].Text();
                if (n.Has("bare")) s.Bare = n["bare"].Bool();
                areas.Add(s);
            }
            return areas;
        }

        /// <summary>A solid as createTerrain takes it; createTerrain checks its kind and arrays as the source does.</summary>
        private static SolidSpec SolidOf(DataNode n)
        {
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

        private static void Only(DataNode n, string[] keys)
        {
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
                if (Array.IndexOf(keys, member.Key) < 0) throw new FormatException(n.Path + "." + member.Key + ": not a key of the baked place format (BAKED-PLACE.md)");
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
