// src/fearmap.js's world-bound functions (slice C8b part 1), line for line: the map of the sides' standing (`own`, `knot`, their heads, in
// Float32Array cells: each sum rounded to float32 as it is stored, as the source's typed arrays do) and each cell's nearest man in the fight.
// Tables: d.FearMap (FEAR_MAP); the caller's AI.standing spec and its `strengthOf` and `inFight` (ai.js strengthNow, physics.js inFight).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    /// <summary>fearmap.js nearestOnMap's result: the nearest man's index in world.fighters and how far he is.</summary>
    public sealed class MapNearest
    {
        public int Who;
        public double Apart;
    }

    public static partial class FearMapFns
    {
        private static double PelvisX(Fighter f) => f.X[P.Pelvis * 3];

        private static double PelvisZ(Fighter f) => f.X[P.Pelvis * 3 + 2];

        // ---- fearmap.js:19 keepFearMap -----------------------------------------------------------------------------------------------------

        /// <summary>The world's fear map, made again every FEAR_MAP.every s or when the count of men changes (world.fearMap).</summary>
        public static FearMap KeepFearMap(AiData d, World world, AiStanding spec, Func<Fighter, double> strengthOf, Func<Fighter, bool> inFight)
        {
            WorldFearMap kept = world.FearMap;
            if (kept != null && world.Time >= kept.At && world.Time - kept.At < d.FearMap.FearMap.Every - 1e-9 && kept.Count == world.Fighters.Count) return kept.Map;
            world.FearMap = new WorldFearMap { At = world.Time, Count = world.Fighters.Count, Map = MakeFearMap(d, world, spec, strengthOf, inFight) };
            world.JsSet("fearMap");
            return world.FearMap.Map;
        }

        // ---- fearmap.js:26 makeFearMap -----------------------------------------------------------------------------------------------------

        /// <summary>The map of two sides (none with works on the field or other than two sides): see the file's header.</summary>
        public static FearMap MakeFearMap(AiData d, World world, AiStanding spec, Func<Fighter, double> strengthOf, Func<Fighter, bool> inFight)
        {
            if (world.Arena.Works != null) return null;
            var corners = new List<string>();
            var seen = new OrderedSet<string>();
            for (int i = 0; i < world.Fighters.Count; i++) if (seen.Add(world.Fighters[i].Corner) && world.Fighters[i].Corner != "grey") corners.Add(world.Fighters[i].Corner);
            if (corners.Count != 2) return null;
            double cell = d.FearMap.FearMap.Cell;
            double reach = spec.Group + spec.GroupFade;
            double minX = double.PositiveInfinity, minZ = double.PositiveInfinity, maxX = double.NegativeInfinity, maxZ = double.NegativeInfinity;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                double x = PelvisX(world.Fighters[i]);
                double z = PelvisZ(world.Fighters[i]);
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (z < minZ) minZ = z;
                if (z > maxZ) maxZ = z;
            }
            double pad = Js.Max(reach, spec.Sight) + 2 * cell;
            double originX = minX - pad;
            double originZ = minZ - pad;
            double nx = Math.Ceiling((maxX - minX + 2 * pad) / cell) + 1;
            double nz = Math.Ceiling((maxZ - minZ + 2 * pad) / cell) + 1;
            int cells = (int)(nx * nz);
            var sides = new OrderedMap<string, FearMapSide>(jsObjectKeys: true);
            for (int c = 0; c < corners.Count; c++)
            {
                var nearest = new int[cells];
                for (int i = 0; i < cells; i++) nearest[i] = -1;
                sides[corners[c]] = new FearMapSide { OwnF32 = NewF32(cells), KnotF32 = NewF32(cells), OwnHeadsF32 = NewF32(cells), KnotHeadsF32 = NewF32(cells), Nearest = nearest };
            }
            double reachSquared = reach * reach * (1 + 1e-9);
            List<Fighter> fighters = world.Fighters;
            for (int index = 0; index < fighters.Count; index += 1)
            {
                Fighter fighter = fighters[index];
                if (!sides.TryGetValue(fighter.Corner, out FearMapSide side) || fighter.Dormant == true) continue;
                double x = PelvisX(fighter);
                double z = PelvisZ(fighter);
                double strength = strengthOf(fighter);
                bool fighting = fighter.Hidden != true && inFight(fighter);
                Lay(spec, side, fighting, x, z, strength, reach, reachSquared, cell, originX, originZ, nx, nz);
                if (!fighting) continue;
                int at = (int)(Js.Round((z - originZ) / cell) * nx + Js.Round((x - originX) / cell));
                int held = side.Nearest[at];
                double centreX = originX + (at % nx) * cell;
                double centreZ = originZ + Math.Floor(at / nx) * cell;
                if (held < 0 || JsMath.Hypot(x - centreX, z - centreZ) < JsMath.Hypot(PelvisX(fighters[held]) - centreX, PelvisZ(fighters[held]) - centreZ)) side.Nearest[at] = index;
            }
            for (int c = 0; c < corners.Count; c++)
            {
                Sweep(fighters, sides[corners[c]].Nearest, 0, 0, (int)nx, (int)nz, 1, new[] { new[] { -1, 0 }, new[] { -1, -1 }, new[] { 0, -1 }, new[] { 1, -1 } }, originX, originZ, cell, nx, nz);
                Sweep(fighters, sides[corners[c]].Nearest, (int)nx - 1, (int)nz - 1, -1, -1, -1, new[] { new[] { 1, 0 }, new[] { 1, 1 }, new[] { 0, 1 }, new[] { -1, 1 } }, originX, originZ, cell, nx, nz);
            }
            return new FearMap { Corners = corners, Sides = sides, OriginX = originX, OriginZ = originZ, Nx = nx, Nz = nz, Cell = cell };
        }

        /// <summary>A Float32Array of `count` zeros (as GroundPlan's).</summary>
        private static float[] NewF32(int count)
        {
            float[] zerosF32 = null;
            Array.Resize(ref zerosF32, count);
            return zerosF32;
        }

        /// <summary>`lay`: a man on his side's map (and its knot's, fighting), each cell within a knot's reach by how fully he counts there.</summary>
        private static void Lay(AiStanding spec, FearMapSide side, bool fighting, double x, double z, double strength, double reach, double reachSquared, double cell, double originX, double originZ, double nx, double nz)
        {
            double head = strength > 0 ? 1 : 0;
            double span = reach + cell;
            double fromI = Js.Max(0, Math.Floor((x - span - originX) / cell));
            double toI = Js.Min(nx - 1, Math.Ceiling((x + span - originX) / cell));
            double fromK = Js.Max(0, Math.Floor((z - span - originZ) / cell));
            double toK = Js.Min(nz - 1, Math.Ceiling((z + span - originZ) / cell));
            for (double k = fromK; k <= toK; k += 1)
            {
                double dz = originZ + k * cell - z;
                for (double i = fromI; i <= toI; i += 1)
                {
                    double dx = originX + i * cell - x;
                    if (dx * dx + dz * dz > reachSquared) continue;
                    double share = Js.Max(0, Js.Min(1, 1 - (JsMath.Hypot(dx, dz) - spec.Group) / spec.GroupFade));
                    if (share <= 0) continue;
                    int at = (int)(k * nx + i);
                    side.OwnF32[at] = JsMath.Fround(side.OwnF32[at] + share * strength);
                    side.OwnHeadsF32[at] = JsMath.Fround(side.OwnHeadsF32[at] + share * head);
                    if (!fighting) continue;
                    side.KnotF32[at] = JsMath.Fround(side.KnotF32[at] + share * strength);
                    side.KnotHeadsF32[at] = JsMath.Fround(side.KnotHeadsF32[at] + share * head);
                }
            }
        }

        /// <summary>`sweep`: each cell's nearest man passed on from the cells before it, in one direction over the grid.</summary>
        private static void Sweep(List<Fighter> fighters, int[] nearest, int fromI, int fromK, int toI, int toK, int by, int[][] steps, double originX, double originZ, double cell, double nx, double nz)
        {
            for (int k = fromK; k != toK; k += by)
            {
                for (int i = fromI; i != toI; i += by)
                {
                    int here = (int)(k * nx + i);
                    double centreX = originX + i * cell;
                    double centreZ = originZ + k * cell;
                    int best = nearest[here];
                    double bestApart = best < 0 ? double.PositiveInfinity : JsMath.Hypot(PelvisX(fighters[best]) - centreX, PelvisZ(fighters[best]) - centreZ);
                    for (int index = 0; index < steps.Length; index += 1)
                    {
                        int ti = i + steps[index][0];
                        int tk = k + steps[index][1];
                        if (ti < 0 || tk < 0 || ti >= nx || tk >= nz) continue;
                        int other = nearest[(int)(tk * nx + ti)];
                        if (other < 0 || other == best) continue;
                        double apart = JsMath.Hypot(PelvisX(fighters[other]) - centreX, PelvisZ(fighters[other]) - centreZ);
                        if (apart < bestApart)
                        {
                            best = other;
                            bestApart = apart;
                        }
                    }
                    nearest[here] = best;
                }
            }
        }

        // ---- fearmap.js:143 nearestOnMap -------------------------------------------------------------------------------------------------

        /// <summary>The nearest man of `corner`'s side in the fight to (x, z) by the map (the 3 x 3 cells round it), whom `accept` takes, or null.</summary>
        public static MapNearest NearestOnMap(World world, FearMap map, string corner, double x, double z, Func<Fighter, bool> accept)
        {
            if (!map.Sides.TryGetValue(corner, out FearMapSide side)) return null;
            double ci = Js.Round((x - map.OriginX) / map.Cell);
            double ck = Js.Round((z - map.OriginZ) / map.Cell);
            int who = -1;
            double best = double.PositiveInfinity;
            for (int dk = -1; dk <= 1; dk += 1)
            {
                for (int di = -1; di <= 1; di += 1)
                {
                    double i = ci + di;
                    double k = ck + dk;
                    if (i < 0 || k < 0 || i >= map.Nx || k >= map.Nz) continue;
                    int index = side.Nearest[(int)(k * map.Nx + i)];
                    if (index < 0 || index == who) continue;
                    Fighter other = world.Fighters[index];
                    double apart = JsMath.Hypot(other.X[P.Pelvis * 3] - x, other.X[P.Pelvis * 3 + 2] - z);
                    if ((apart < best || (apart == best && index < who)) && accept(other))
                    {
                        who = index;
                        best = apart;
                    }
                }
            }
            return who < 0 ? null : new MapNearest { Who = who, Apart = best };
        }
    }
}
