using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A story place's file drawn in Scottish masonry (pure; 12-25): its ground's solids each in its "stone" (ScotsKit.Solid, ScotsKit.Ramp), its
    /// "dress" list and its "ladders" (ScotsKit.Dress). The file is in the simulation's plan; <c>north</c> says how that plan's north lies in the
    /// picture (the story's ground gives its own: the one place that knows), so nothing here holds a sign.
    /// </summary>
    public static class ScotsPlace
    {
        /// <summary>
        /// Everything of the file that is seen, into <paramref name="mesh"/>. A solid standing on the world's floor (bottom 0) is drawn down to
        /// <paramref name="deep"/>, so nothing floats over the sea. <paramref name="skip"/>: solids the caller draws itself (by id); <paramref name="gone"/>: solids not drawn at all (by their place in the list).
        /// </summary>
        public static void Build(TownMesh mesh, DataNode file, Func<double, double> north, ScotsStyle style, double deep, Func<string, bool> skip = null, HashSet<int> gone = null)
        {
            Ground(mesh, file, north, style, deep, skip, gone);
            Dress(mesh, file, north, style);
        }

        /// <summary>The file's ground, each solid in its stone (a solid with no "stone": a wall is rubble, a ramp earth, a slab flags).</summary>
        public static void Ground(TownMesh mesh, DataNode file, Func<double, double> north, ScotsStyle style, double deep, Func<string, bool> skip = null, HashSet<int> gone = null)
        {
            // (the living rock: its solids are gathered and drawn as one crag surface, no box of it)
            var rocks = new List<double[]>();
            int index = -1;
            foreach (DataNode solid in file["ground"].Items)
            {
                index++;
                if (gone != null && gone.Contains(index)) continue;   // (the baked rock has its place: ScotsCrag)
                if (solid.Has("stone") && solid["stone"].Text() == "crag" && solid["kind"].Text() == "slab")
                {
                    string id = solid.Has("id") ? solid["id"].Text() : null;
                    if (skip != null && id != null && skip(id)) continue;
                    double[] at = Numbers(solid["at"]), size = Numbers(solid["size"]);
                    rocks.Add(new[] { at[0] - size[0] / 2, at[0] + size[0] / 2, at[1] - size[1] / 2, at[1] + size[1] / 2, solid["top"].Number() });
                }
                else Solid(mesh, solid, north, style, deep, skip);
            }
            if (rocks.Count > 0) ScotsKit.CragMass(mesh, north, style, rocks, Floor(file));
        }

        /// <summary>One solid of a place file's "ground" list.</summary>
        public static void Solid(TownMesh mesh, DataNode solid, Func<double, double> north, ScotsStyle style, double deep, Func<string, bool> skip = null)
        {
            string kind = solid["kind"].Text(), id = solid.Has("id") ? solid["id"].Text() : null;
            if (skip != null && id != null && skip(id)) return;
            double yaw = solid.Has("yaw") ? solid["yaw"].Number() : 0;
            // (a beach falls north or south: a ramp turned by a quarter, its long side along north)
            bool quarter = kind == "ramp" && Math.Abs(Math.Abs(yaw) - Math.PI / 2) < 1e-6;
            if (!quarter && Math.Abs(yaw) > 1e-9) throw new NotSupportedException("scots place: " + id + " is turned; the kit draws square-on solids");
            double[] at = Numbers(solid["at"]), size = Numbers(solid["size"]);
            if (quarter) size = new[] { size[1], size[0] };
            double x0 = at[0] - size[0] / 2, x1 = at[0] + size[0] / 2, z0 = at[1] - size[1] / 2, z1 = at[1] + size[1] / 2;
            // (a wall stands a hair proud of its own box (2 mm; a window's pane lies 4 mm off the box): where a wall's face and the rock's lie in one plane, as round a room cut into the rock, the wall is what is seen and the two do not flicker)
            if (kind == "wall") { x0 -= 0.002; x1 += 0.002; z0 -= 0.002; z1 += 0.002; }
            double bottom = solid.Has("bottom") ? solid["bottom"].Number() : 0;
            if (bottom <= 0.01) bottom = deep;
            string stone = solid.Has("stone") ? solid["stone"].Text() : kind == "wall" ? "rubble" : kind == "ramp" ? "earth" : "flags";
            if (quarter) ScotsKit.RampNorth(mesh, north, style, stone, x0, x1, z0, z1, bottom, solid[yaw > 0 ? "from" : "to"].Number(), solid[yaw > 0 ? "to" : "from"].Number());
            else if (kind == "ramp") ScotsKit.Ramp(mesh, north, style, stone, x0, x1, z0, z1, bottom, solid["from"].Number(), solid["to"].Number());
            else ScotsKit.Solid(mesh, north, style, stone, kind, id, x0, x1, bottom, solid["top"].Number(), z0, z1);
        }

        /// <summary>The plants of the file's moors (its "moor" dress pieces), in the place's plan: the viewer stands the game's own tufts there (ScotsMoor).</summary>
        public static List<ScotsPlant> Plants(DataNode file)
        {
            var plants = new List<ScotsPlant>();
            if (file.Has("dress"))
                foreach (DataNode piece in file["dress"].Items)
                    if (piece["kind"].Text() == "moor") ScotsKit.MoorPlants(Piece(piece), plants);
            return plants;
        }

        /// <summary>The file's "dress" and "ladders": what is seen and never walked.</summary>
        public static void Dress(TownMesh mesh, DataNode file, Func<double, double> north, ScotsStyle style)
        {
            Func<double, double, double> floor = Floor(file);
            if (file.Has("dress"))
                foreach (DataNode piece in file["dress"].Items) ScotsKit.Dress(mesh, north, style, Piece(piece), floor);
            if (file.Has("ladders"))
                foreach (DataNode ladder in file["ladders"].Items)
                {
                    double[] foot = Numbers(ladder["foot"]), head = Numbers(ladder["head"]);
                    ScotsKit.Dress(mesh, north, style, new ScotsPiece { Kind = "ladder", Points = new[] { foot[0], foot[1], foot[2], head[0], head[1], head[2] } }, floor);
                }
        }

        /// <summary>The open ground's height at a plan point: the highest top of the solids that stand on the world's floor there (walls apart).</summary>
        public static Func<double, double, double> Floor(DataNode file)
        {
            var boxes = new List<double[]>();
            foreach (DataNode solid in file["ground"].Items)
            {
                string kind = solid["kind"].Text();
                if (kind == "wall" || (solid.Has("bottom") && solid["bottom"].Number() > 0.01)) continue;
                double[] at = Numbers(solid["at"]), size = Numbers(solid["size"]);
                bool ramp = kind == "ramp";
                boxes.Add(new[] { at[0] - size[0] / 2, at[0] + size[0] / 2, at[1] - size[1] / 2, at[1] + size[1] / 2, ramp ? solid["from"].Number() : solid["top"].Number(), ramp ? solid["to"].Number() : solid["top"].Number() });
            }
            // (the place's other parts, as the generator wrote them beside this one: [x0, x1, z0, z1, top] each)
            if (file.Has("beside"))
                foreach (DataNode row in file["beside"].Items)
                {
                    double[] b = Numbers(row);
                    boxes.Add(new[] { b[0], b[1], b[2], b[3], b[4], b[4] });
                }
            return (x, z) =>
            {
                double high = 0;
                foreach (double[] b in boxes)
                    if (x >= b[0] && x <= b[1] && z >= b[2] && z <= b[3]) high = Math.Max(high, b[4] + (b[5] - b[4]) * (x - b[0]) / Math.Max(1e-9, b[1] - b[0]));
                return high;
            };
        }

        /// <summary>One entry of a "dress" list as the kit takes it.</summary>
        public static ScotsPiece Piece(DataNode n)
        {
            var p = new ScotsPiece { Kind = n["kind"].Text(), Id = n.Has("id") ? n["id"].Text() : null, Stone = n.Has("stone") ? n["stone"].Text() : null };
            if (n.Has("sides")) p.Sides = n["sides"].Text();
            if (n.Has("of")) p.Of = n["of"].Text();
            p.Count = (int)Num(n, "count"); p.Worn = Flag(n, "worn");
            if (n.Has("at")) p.At = Numbers(n["at"]);
            if (n.Has("size")) p.Size = Numbers(n["size"]);
            if (n.Has("y")) p.Y = n["y"].IsNumber ? new[] { n["y"].Number() } : Numbers(n["y"]);
            if (n.Has("points")) p.Points = Flat(n["points"]);
            if (n.Has("chimneys")) p.Chimneys = Flat(n["chimneys"]);
            p.Width = Num(n, "width"); p.Facing = Num(n, "facing"); p.Lit = Num(n, "lit"); p.Eave = Num(n, "eave"); p.Ridge = Num(n, "ridge");
            p.Spring = Num(n, "spring"); p.Crown = Num(n, "crown"); p.Out = Num(n, "out"); p.Yaw = Num(n, "yaw"); p.High = Num(n, "high");
            p.AlongX = !n.Has("axis") || n["axis"].Text() == "x";
            p.Crowsteps = Flag(n, "crowsteps"); p.Low = Flag(n, "low"); p.Upright = Flag(n, "upright"); p.House = Flag(n, "house");
            if (n.Has("sea")) { p.Sea = true; p.High = n["sea"].Number(); }
            return p;
        }

        private static double Num(DataNode n, string key) => n.Has(key) && n[key].IsNumber ? n[key].Number() : 0;
        private static bool Flag(DataNode n, string key) => n.Has(key) && n[key].IsBool && n[key].Bool();

        private static double[] Numbers(DataNode list)
        {
            var numbers = new double[list.Count];
            for (int i = 0; i < numbers.Length; i++) numbers[i] = list[i].Number();
            return numbers;
        }

        // A list of points (each a list of numbers) as one run of numbers.
        private static double[] Flat(DataNode list)
        {
            var numbers = new List<double>();
            foreach (DataNode item in list.Items)
                if (item.IsNumber) numbers.Add(item.Number());
                else foreach (DataNode n in item.Items) numbers.Add(n.Number());
            return numbers.ToArray();
        }
    }
}
