// A baked place made from the sim's own data (P-BAKE-R's proof exporter, BAKED-PLACE.md section 7): the floor a world fights on (world.arena
// after createWorld: its half sizes and flags, the land the lie or a land file laid under it, its soft ground) and the place's solids as
// terrain.js createTerrain took them. What the exporter writes is checked against what it was given before it is returned: the baked
// floor's Arena must equal the fought one by value (SameFloor), so a part the format does not hold fails here, naming it, never later as a
// world that differs. The editor's baker (the MacBook, BAKED-PLACE.md section 8) writes the same format from the Unity scene instead.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    public static class BakedPlaceExport
    {
        /// <summary>
        /// The place <paramref name="place"/> with one floor, <paramref name="floor"/>, baked from <paramref name="fought"/> (a world's arena):
        /// its land and soft ground as the floor's own (they were laid for this floor), its flags, and its terrain as
        /// <paramref name="placeSolids"/> (in the place's frame, the floor's middle at <paramref name="floorAt"/>), which must compile to the
        /// fought terrain. <paramref name="surface"/> is the place's ground kind (surface.js PLACE_SURFACE), or null.
        /// </summary>
        public static BakedPlace Of(Config config, string place, string floor, Arena fought, double[] floorAt = null, IList<SolidSpec> placeSolids = null, string surface = null)
        {
            if (fought == null) throw new ArgumentNullException(nameof(fought));
            floorAt ??= new double[] { 0, 0 };
            Works works = fought.Works;
            if (works != null)
            {
                if (works.Walls != null) throw Unheld(place, "works.walls");
                if (works.Stakes != null) throw Unheld(place, "works.stakes");
                if (works.Ditches != null) throw Unheld(place, "works.ditches");
                if (works.PlaceDraws != null) throw Unheld(place, "works.placeDraws");
                if (works.Breach != null) throw Unheld(place, "works.breach");
                if (works.Ladders != null) throw Unheld(place, "works.ladders");
                if (works.Gatehouse != null) throw Unheld(place, "works.gatehouse");
            }
            var f = new BakedFloor
            {
                Name = floor, At = new[] { floorAt[0], floorAt[1] }, HalfX = fought.HalfX, HalfZ = fought.HalfZ, Ring = fought.Ring, Camps = fought.Camps,
                Forts = fought.Forts, Paddies = fought.Paddies, Storm = fought.Storm, Open = fought.Open,
                Drop = fought.Drop == null ? null : new Drop { At = fought.Drop.At, Floor = fought.Drop.Floor, To = fought.Drop.To, Reason = fought.Drop.Reason },
                Ride = fought.Ride == null ? null : new ArenaRide { X = BakedPlace.Copy(fought.Ride.X), Z = BakedPlace.Copy(fought.Ride.Z), Edge = fought.Ride.Edge },
            };
            if (works?.Ground != null)
            {
                f.Ground = new List<BakedField>(works.Ground.Count);
                for (int i = 0; i < works.Ground.Count; i++)
                {
                    Ground g = works.Ground[i];
                    f.Ground.Add(new BakedField { At = BakedPlace.Copy(g.At), Size = BakedPlace.Copy(g.Size), Cells = BakedPlace.Copy(g.Cells), Heights = BakedPlace.Copy(g.Heights), Base = g.Base });
                }
            }
            if (works?.Soft != null) f.Soft = new List<Soft>(works.Soft);
            var baked = new BakedPlace { Place = place, Surface = surface };
            baked.Floors[floor] = f;
            if (fought.Terrain != null)
            {
                if (placeSolids == null) throw new ArgumentException(place + ": the fought floor has a terrain; its solids (as createTerrain took them) are needed to bake it");
                baked.Solids = new List<SolidSpec>(placeSolids.Count);
                for (int i = 0; i < placeSolids.Count; i++) baked.Solids.Add(BakedPlace.MovedSolid(placeSolids[i], 0, 0));
                baked.Sea = fought.Terrain.Sea;
            }
            // A fresh reading of the baked place (its own objects) must make the fought floor again.
            BakedPlace again = BakedPlace.Parse(Data.Parse(baked.Text(), BakedPlace.PathOf(BakedPlace.KeyOf(place))), null);
            string why = SameFloor(fought, again.ArenaOf(floor, config));
            if (why != null) throw new InvalidOperationException(place + ": the baked floor is not the fought one: " + why);
            return baked;
        }

        private static NotPortedException Unheld(string place, string key) =>
            new NotPortedException(place + ": the fought floor holds arena." + key + ", which baked place format v1 does not hold (BAKED-PLACE.md section 9)");

        /// <summary>
        /// Null where <paramref name="a"/> and <paramref name="b"/> are the same floor by value (every number by its bits): half sizes, flags,
        /// drop and ride, works ground and soft, and the compiled terrain (every solid's fields, the grid's cells and which solids each lists);
        /// else the first difference.
        /// </summary>
        public static string SameFloor(Arena a, Arena b)
        {
            if (!Same(a.HalfX, b.HalfX) || !Same(a.HalfZ, b.HalfZ)) return "half sizes";
            if (a.Ring != b.Ring || a.Camps != b.Camps || a.Forts != b.Forts || a.Paddies != b.Paddies || a.Storm != b.Storm || a.Open != b.Open) return "flags";
            if ((a.Drop == null) != (b.Drop == null)) return "drop";
            if (a.Drop != null && (!Same(a.Drop.At, b.Drop.At) || !Same(a.Drop.Floor, b.Drop.Floor) || !Same(a.Drop.To, b.Drop.To) || a.Drop.Reason != b.Drop.Reason)) return "drop";
            if ((a.Ride == null) != (b.Ride == null)) return "ride";
            if (a.Ride != null && (!Same(a.Ride.X, b.Ride.X) || !Same(a.Ride.Z, b.Ride.Z) || !Same(a.Ride.Edge, b.Ride.Edge))) return "ride";
            List<Ground> ga = a.Works?.Ground, gb = b.Works?.Ground;
            if ((ga == null) != (gb == null) || (ga != null && ga.Count != gb.Count)) return "works.ground";
            for (int i = 0; ga != null && i < ga.Count; i++)
                if (!Same(ga[i].At, gb[i].At) || !Same(ga[i].Size, gb[i].Size) || !Same(ga[i].Cells, gb[i].Cells) || !Same(ga[i].Heights, gb[i].Heights) || !Same(ga[i].Base, gb[i].Base))
                    return "works.ground[" + i + "]";
            List<Soft> sa = a.Works?.Soft, sb = b.Works?.Soft;
            if ((sa == null) != (sb == null) || (sa != null && sa.Count != sb.Count)) return "works.soft";
            for (int i = 0; sa != null && i < sa.Count; i++)
            {
                Soft x = sa[i], y = sb[i];
                if (!Same(x.X, y.X) || !Same(x.Z, y.Z) || !Same(x.Depth, y.Depth) || !Same(x.Firm, y.Firm) || !Same(x.Viscosity, y.Viscosity) || !Same(x.Footing, y.Footing)
                    || x.Surface != y.Surface || !Same(x.Edge, y.Edge) || !Same(x.Water, y.Water) || x.Shape != y.Shape || x.Murk != y.Murk || x.Bare != y.Bare)
                    return "works.soft[" + i + "]";
            }
            TerrainData ta = a.Terrain, tb = b.Terrain;
            if ((ta == null) != (tb == null)) return "terrain";
            if (ta == null) return null;
            if (!Same(ta.Sea, tb.Sea) || !Same(ta.Cell, tb.Cell) || ta.Ceilings != tb.Ceilings || ta.Solids.Count != tb.Solids.Count) return "terrain";
            for (int i = 0; i < ta.Solids.Count; i++)
            {
                Solid p = ta.Solids[i], q = tb.Solids[i];
                bool same = p.Id == q.Id && p.Shape == q.Shape && Same(p.Cx, q.Cx) && Same(p.Cz, q.Cz) && Same(p.Hu, q.Hu) && Same(p.Hv, q.Hv) && Same(p.Cos, q.Cos)
                    && Same(p.Sin, q.Sin) && Same(p.Bottom, q.Bottom) && Same(p.Top, q.Top) && Same(p.Lo, q.Lo) && Same(p.Hi, q.Hi) && Same(p.Steps, q.Steps)
                    && Same(p.Rise, q.Rise) && Same(p.Ex, q.Ex) && Same(p.Ez, q.Ez) && p.Low == q.Low && p.Rail == q.Rail && Same(p.Nu, q.Nu) && Same(p.Nv, q.Nv)
                    && Same(p.Heights, q.Heights);
                if (!same) return "terrain.solids[" + i + "]";
            }
            if (ta.Grid.Count != tb.Grid.Count) return "terrain.grid";
            var cells = new List<KeyValuePair<double, List<Solid>>>(tb.Grid.Count);
            foreach (KeyValuePair<double, List<Solid>> cell in tb.Grid) cells.Add(cell); // js-for-of (the grid's cells in their order)
            int at = 0;
            foreach (KeyValuePair<double, List<Solid>> cell in ta.Grid) // js-for-of (the grid's cells in their order)
            {
                KeyValuePair<double, List<Solid>> other = cells[at++];
                if (!Same(cell.Key, other.Key) || cell.Value.Count != other.Value.Count) return "terrain.grid";
                for (int k = 0; k < cell.Value.Count; k++)
                    if (ta.Solids.IndexOf(cell.Value[k]) != tb.Solids.IndexOf(other.Value[k])) return "terrain.grid";
            }
            return null;
        }

        private static bool Same(double x, double y) => BitConverter.DoubleToInt64Bits(x) == BitConverter.DoubleToInt64Bits(y);

        private static bool Same(double? x, double? y) => x == null ? y == null : y != null && Same(x.Value, y.Value);

        private static bool Same(double[] x, double[] y)
        {
            if (x == null || y == null) return x == y;
            if (x.Length != y.Length) return false;
            for (int i = 0; i < x.Length; i++) if (!Same(x[i], y[i])) return false;
            return true;
        }
    }
}
