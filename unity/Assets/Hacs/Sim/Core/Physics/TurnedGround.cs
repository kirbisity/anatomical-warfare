using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// A floor's ground turned over in z, from the place's plan (where it is written and drawn: x east, z south) into the simulation's space (z to the left of a man who faces +x): its relief,
    /// mud, walls, stakes, ditches, ladders, houses and its edge. Done once, as a world is made (<see cref="SimSpace"/>); a floor with nothing on it is itself.
    /// </summary>
    public static class TurnedGround
    {
        public static Arena Of(Config config, Arena plan)
        {
            if (plan == null || plan.Works == null && plan.Terrain == null && plan.Drop == null && plan.Ride == null) return plan;
            var turned = new Arena
            {
                HalfX = plan.HalfX, HalfZ = plan.HalfZ, Ring = plan.Ring, Works = Works(plan.Works), Camps = plan.Camps, Forts = plan.Forts, Paddies = plan.Paddies, Storm = plan.Storm,
                Terrain = plan.Terrain == null ? null : Terrain.Turned(config, plan.Terrain), Open = plan.Open,
                Drop = plan.Drop == null ? null : new Drop { At = plan.Drop.At, Floor = plan.Drop.Floor, To = plan.Drop.To, Reason = plan.Drop.Reason, Turned = !plan.Drop.Turned },
                Ride = plan.Ride == null ? null : new ArenaRide { X = plan.Ride.X, Z = Range(plan.Ride.Z), Edge = plan.Ride.Edge },
            };
            JsKeyLog own = ((IJsKeyLogged)plan).KeyLog;
            if (own != null)
            {
                var keys = new string[own.Count];
                for (int i = 0; i < own.Count; i++) keys[i] = own.KeyAt(i);
                turned.JsKeysFrom(keys);
                for (int i = 0; i < own.Count; i++) if (own.UndefinedAt(i)) turned.JsSetUndefined(keys[i]);
            }
            return turned;
        }

        /// <summary>The sides' orders from their plan: each man's place across, a wing's one flank, a train's place (what the plan writes as [back, across], across its z).</summary>
        public static OrderedMap<string, SideOrder> Of(OrderedMap<string, SideOrder> plan)
        {
            if (plan == null) return null;
            var turned = new OrderedMap<string, SideOrder>();
            foreach (KeyValuePair<string, SideOrder> side in plan) // js-for-of
            {
                SideOrder order = side.Value;
                if (order != null && (order.Layout != null || order.Wings?.Side != null || order.Train?.Across != null))
                {
                    order = order.Copy();
                    if (order.Layout != null)
                    {
                        var layout = new double[order.Layout.Length][];
                        for (int i = 0; i < layout.Length; i++)
                        {
                            double[] at = order.Layout[i];
                            if (at != null && at.Length > 1) { at = (double[])at.Clone(); at[1] = -at[1]; }
                            layout[i] = at;
                        }
                        order.Layout = layout;
                    }
                    if (order.Wings?.Side != null) { order.Wings = order.Wings.Copy(); order.Wings.Side = -order.Wings.Side; }
                    if (order.Train?.Across != null) order.Train = new TrainOrder { Back = order.Train.Back, Across = -order.Train.Across };
                }
                turned[side.Key] = order;
            }
            return turned;
        }

        /// <summary>The guns from their plan.</summary>
        public static IReadOnlyList<GunOrder> Of(IReadOnlyList<GunOrder> plan)
        {
            if (plan == null) return null;
            var turned = new List<GunOrder>(plan.Count);
            foreach (GunOrder gun in plan) turned.Add(new GunOrder { Kind = gun.Kind, At = At(gun.At), Facing = At(gun.Facing), Arc = gun.Arc, Crew = gun.Crew, Load = gun.Load, Corner = gun.Corner, Rounds = gun.Rounds }); // js-for-of
            return turned;
        }

        private static double[] Range(double[] z) => z == null ? null : new[] { -z[1], -z[0] };
        private static double[] At(double[] xz)
        {
            // (a ditch's points have their depth and width after them)
            var turned = (double[])xz?.Clone();
            if (turned != null) turned[1] = -turned[1];
            return turned;
        }

        /// <summary>A line turned over, walked the other way: what was on its left is on its left still (a ditch's near bank, a wall's face).</summary>
        private static List<double[]> Line(List<double[]> points)
        {
            if (points == null) return null;
            var line = new List<double[]>(points.Count);
            for (int i = points.Count - 1; i >= 0; i--) line.Add(At(points[i]));
            return line;
        }

        private static double Length(List<double[]> points)
        {
            double length = 0;
            for (int i = 0; i + 1 < points.Count; i++) length += JsMath.Hypot(points[i + 1][0] - points[i][0], points[i + 1][1] - points[i][1]);
            return length;
        }

        private static Works Works(Works plan)
        {
            if (plan == null) return null;
            var works = new Works { PlaceDraws = plan.PlaceDraws, Breach = plan.Breach, Gatehouse = plan.Gatehouse };
            if (plan.Ground != null) { works.Ground = new List<Ground>(); foreach (Ground field in plan.Ground) works.Ground.Add(Field(field)); } // js-for-of
            if (plan.Soft != null) { works.Soft = new List<Soft>(); foreach (Soft area in plan.Soft) works.Soft.Add(Area(area)); } // js-for-of
            if (plan.Walls != null)
            {
                works.Walls = new List<WorksWall>();
                foreach (WorksWall wall in plan.Walls) // js-for-of
                {
                    double length = Length(wall.Points);
                    List<double[]> gaps = null;
                    if (wall.Gaps != null) { gaps = new List<double[]>(); for (int i = wall.Gaps.Count - 1; i >= 0; i--) gaps.Add(new[] { length - wall.Gaps[i][1], length - wall.Gaps[i][0] }); }
                    works.Walls.Add(new WorksWall { Points = Line(wall.Points), Height = wall.Height, Kind = wall.Kind, Gaps = gaps, Cover = wall.Cover, Solid = wall.Solid, ScreenHeight = wall.ScreenHeight, Screen = wall.Screen });
                }
            }
            if (plan.Stakes != null)
            {
                works.Stakes = new List<Stake>();
                foreach (Stake line in plan.Stakes) // js-for-of
                    works.Stakes.Add(new Stake { From = At(line.From), To = At(line.To), Rows = line.Rows, Every = line.Every, RowGap = line.RowGap, Toward = line.Toward, Height = line.Height, Reach = line.Reach, Stagger = line.Stagger });
            }
            if (plan.Ditches != null)
            {
                works.Ditches = new List<Ditch>();
                foreach (Ditch ditch in plan.Ditches) works.Ditches.Add(new Ditch { From = At(ditch.To), To = At(ditch.From), Points = Line(ditch.Points), Profile = ditch.Profile, Apron = ditch.Apron }); // js-for-of
            }
            if (plan.Ladders != null)
            {
                works.Ladders = new List<WorksLadder>();
                foreach (WorksLadder ladder in plan.Ladders) works.Ladders.Add(new WorksLadder { X = ladder.X, Z = -ladder.Z, Height = ladder.Height, Base = ladder.Base, Run = ladder.Run }); // js-for-of
            }
            return works;
        }

        private static Ground Field(Ground plan) =>
            new Ground { At = At(plan.At), Size = plan.Size, Cells = plan.Cells, Heights = Rows(plan.Heights, (int)plan.Cells[0] + 1), Base = plan.Base };

        /// <summary>A grid of heights (index i + j * row) with its rows in the other order.</summary>
        internal static double[] Rows(double[] heights, int row)
        {
            var turned = new double[heights.Length];
            int rows = heights.Length / row;
            for (int j = 0; j < rows; j++) System.Array.Copy(heights, j * row, turned, (rows - 1 - j) * row, row);
            return turned;
        }

        private static Soft Area(Soft plan)
        {
            var area = new Soft { X = plan.X, Z = Range(plan.Z), Depth = plan.Depth, Firm = plan.Firm, Viscosity = plan.Viscosity, Footing = plan.Footing, Surface = plan.Surface, Edge = plan.Edge, Water = plan.Water, Shape = plan.Shape, Murk = plan.Murk, Bare = plan.Bare };
            return area;
        }
    }

    public static partial class Terrain
    {
        /// <summary>A terrain turned over in z: each solid where its mirror image lies, a field's rows in the other order.</summary>
        /// <remarks>Made once for a plan and kept with it: a place's floor is the same in every bout on it (its solids are many), as the plan itself is shared.</remarks>
        internal static TerrainData Turned(Config config, TerrainData plan)
        {
            if (plan.Over == null || plan.OverMargin != config.World.Terrain.Margin) { plan.Over = TurnedOver(config, plan); plan.OverMargin = config.World.Terrain.Margin; }
            return plan.Over;
        }

        private static TerrainData TurnedOver(Config config, TerrainData plan)
        {
            var parts = new List<Solid>(plan.Solids.Count);
            for (int i = 0; i < plan.Solids.Count; i++)
            {
                Solid s = plan.Solids[i];
                parts.Add(new Solid
                {
                    Id = s.Id, Shape = s.Shape, Cx = s.Cx, Cz = -s.Cz, Hu = s.Hu, Hv = s.Hv, Cos = s.Cos, Sin = -s.Sin, Bottom = s.Bottom, Top = s.Top, Lo = s.Lo, Hi = s.Hi, Steps = s.Steps, Rise = s.Rise,
                    Ex = s.Ex, Ez = s.Ez, Stamp = 0, Low = s.Low, Rail = s.Rail, Nu = s.Nu, Nv = s.Nv, Heights = s.Heights == null ? null : TurnedGround.Rows(s.Heights, (int)s.Nu + 1),
                });
            }
            return OnGrid(parts, plan.Cell, config.World.Terrain.Margin, plan.Sea);
        }
    }
}
