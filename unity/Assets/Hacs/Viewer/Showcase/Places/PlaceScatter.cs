using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The landscape's trees and rocks (PlaceLandscape; pure, no Unity): woods where the family's clumping noise says, lone trees between, rocks where the land is steep
    /// and boulders in the rivers' beds; by the family's densities and kinds, thinner on the steep, never on the floor and its keep, in the water or on a pad, and
    /// past the near planting's reach (PlacePlants: the source's own planting stands there). Unity's frame about the floor's middle. PlaceLandscapeStage writes them
    /// into the Terrains' treeInstances (Unity's own, painted over in the editor) and draws them; the camera arm's trunks (<see cref="Posts"/>) come from the same list.
    /// </summary>
    public static class PlaceScatter
    {
        public enum Kind { Pine, Fir, Broad, Young, Shrub, Dead, Rock, Boulder }

        /// <summary>One thing stood: its kind, where (Unity x, z), how tall (m; a rock its size) and its turn (degrees).</summary>
        public struct Thing
        {
            public Kind Kind;
            public double X, Z, Height, Turn;
        }

        public static bool IsTree(Kind k) => k <= Kind.Dead;

        /// <summary>A trunk the camera keeps out of: every tree but a shrub.</summary>
        public static bool IsTrunk(Kind k) => IsTree(k) && k != Kind.Shrub;

        /// <summary>The kinds' heights (m, least and most).</summary>
        public static readonly double[][] Heights =
        {
            new double[] { 14, 22 }, new double[] { 12, 20 }, new double[] { 9, 15 }, new double[] { 4, 8 }, new double[] { 1, 2.6 }, new double[] { 6, 10 },
            new double[] { 0.4, 1.6 }, new double[] { 1.4, 3.4 },
        };

        /// <summary>Where and how many: the trees start <see cref="From"/> m past the kept rectangle and past <see cref="NearReach"/> m of the middle, out to <see cref="Reach"/> m;
        /// the most of each; the steepest slope a tree stands on, and the slope rocks begin on.</summary>
        public sealed class Rules
        {
            public double From = 8, NearReach = 25, Reach = 2600;
            // (next18: out to 2600 m, the page's far woods' reach (config.js: the meadow's 9000 broadleaf from 480 to 2600 m), 24000 at most: at 1800 m and 9000 the nearest
            // kept left the far hills bare and pale beyond the first kilometre, where the page's are dark with wood; past 200 m each is a six-triangle impostor)
            public int MaxTrees = 24000, MaxRocks = 2500;
            public double TreeSlope = 0.9, RockSlope = 0.35;
            /// <summary>(12-21, judged in Unity) a wood starts this many metres past the locked area, full by <see cref="WoodFull"/> m: the chase camera sees the fight against
            /// open ground and a wood's edge beyond it, not through trunks; lone trees nearer are a third as many.</summary>
            public double WoodFrom = 40, WoodFull = 90;
            /// <summary>The bands: out to each distance (m from the middle), the cell (m) one draw covers.</summary>
            public double[] BandTo = { 300, 800, 1800, 2600 }, BandCell = { 6, 10, 18, 24 };
            /// <summary>(live3) Undergrowth: within <see cref="SkirtReach"/> m of the middle each trunk has a skirt of shrubs at its foot (<see cref="SkirtShrubs"/> on the
            /// mean, 1.2 to 3.5 m out), and each building's pad <see cref="PadShrubs"/> about it, so no trunk or wall stands straight out of a lawn.</summary>
            public double SkirtReach = 450, SkirtShrubs = 1.4, PadShrubs = 4;
        }

        private static double Unit(int a, int b, int seed, int salt)
        {
            unchecked
            {
                uint h = (uint)a * 0x8da6b343u ^ (uint)b * 0xd8163841u ^ (uint)(seed + salt * 977) * 0xcb1ab31fu;
                h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12; h *= 0x297a2d39u; h ^= h >> 15;
                return (h & 0xffffff) / 16777216.0;
            }
        }

        private static Kind Pick(double[] weights, double u)
        {
            double sum = 0;
            for (int k = 0; k < weights.Length; k++) sum += weights[k];
            if (sum <= 0) return Kind.Shrub;
            double at = u * sum;
            for (int k = 0; k < weights.Length; k++) { if (at < weights[k]) return (Kind)k; at -= weights[k]; }
            return (Kind)(weights.Length - 1);
        }

        /// <summary>(live3) The woods' noise at Unity (<paramref name="x"/>, <paramref name="z"/>): a wood stands where it passes 1 - the recipe's <see cref="PlaceLandscape.Recipe.Woods"/>.</summary>
        public static double WoodAt(PlaceLandscape.Recipe r, int seed, double x, double z) =>
            0.5 + 0.5 * PlaceRelief.Noise(x / r.WoodScale + 17.3, z / r.WoodScale - 4.1, seed + 31) * 1.2 + 0.15 * PlaceRelief.Noise(x / (r.WoodScale * 0.3), z / (r.WoodScale * 0.3), seed + 37);

        /// <summary>(live5) The far woods as trees: past <paramref name="from"/> m (the planted trees' farthest; else <see cref="FarFrom"/>) out to <see cref="FarReach"/> m, a clump of broad crowns a
        /// <see cref="FarCell"/> m cell where the woods' noise says wood (as the near scatter reads it) and along the hedgerows between the fields (a second noise's
        /// contour), as broad trees <see cref="FarTall"/> times their kind's height: each is a six-triangle impostor (PlaceLandscapeStage), a few pixels across, and
        /// together they draw the far hills' dark woods and treelines in the haze, where the far Terrain stood bare and pale beyond the planted 2.6 km.</summary>
        public static double FarFrom = 2500, FarReach = 7000, FarCell = 70, FarHedges = 0.035, FarTall = 1.8;
        public static int FarMost = 30000, FarClump = 3;

        public static List<Thing> FarWoods(PlaceLandscape.Plan plan, Func<double, double, double> heightAt, double from = -1)
        {
            var far = new List<Thing>();
            if (from < 0) from = FarFrom;
            if (!plan.Has(PlaceLandscape.Piece.Trees) || FarMost <= 0 || FarReach <= from) return far;
            PlaceLandscape.Recipe r = plan.Recipe;
            if (r.Woods <= 0.1) return far;
            int seed = plan.Seed;
            double edge = 1 - r.Woods;
            int cells = (int)Math.Ceiling(FarReach / FarCell);
            for (int gz = -cells; gz < cells; gz++)
                for (int gx = -cells; gx < cells; gx++)
                {
                    double x = (gx + Unit(gx, gz, seed, 501)) * FarCell, z = (gz + Unit(gx, gz, seed, 502)) * FarCell;
                    double ring = Math.Sqrt(x * x + z * z);
                    if (ring < from || ring > FarReach || plan.Wet(x, z, 4)) continue;
                    double wood = WoodAt(r, seed, x, z);
                    double hedge = 0.5 + 0.5 * PlaceRelief.Noise(x / 420.0 + 3.7, z / 420.0 - 8.9, seed + 53);
                    bool inWood = wood > edge, onHedge = Math.Abs(hedge - 0.5) < FarHedges;
                    if (!inWood && !onHedge) continue;
                    // (a wood's cell holds a clump of three, a hedgerow's two: the far woods read as dark masses and lines, not a scatter of dots)
                    int count = inWood ? FarClump : 2;
                    for (int k = 0; k < count; k++)
                    {
                        double tx = x + (k == 0 ? 0 : (Unit(gx, gz, seed, 510 + k) - 0.5) * FarCell * 0.8), tz = z + (k == 0 ? 0 : (Unit(gx, gz, seed, 520 + k) - 0.5) * FarCell * 0.8);
                        if (k > 0 && plan.Wet(tx, tz, 4)) continue;
                        if (PlaceLandscape.Slope(heightAt, tx, tz, 8) > r.FarSlope) continue;
                        Thing t = Make((Kind)r.FarKind, tx, tz, Unit(gx, gz, seed, 504 + k * 7), Unit(gx, gz, seed, 505 + k * 7));
                        if (r.BroadHeights != null) t.Height = r.BroadHeights[0] + (r.BroadHeights[1] - r.BroadHeights[0]) * Unit(gx, gz, seed, 504 + k * 7);
                        t.Height *= (1 + (FarTall - 1) * Math.Min(1, Math.Max(0, (ring - from) / 2500))) * (inWood ? 1.0 : 0.8);   // (larger crowns farther: clumps, not single trees, a few pixels each)
                        far.Add(t);
                    }
                }
            if (far.Count > FarMost) Keep(far, FarMost);
            return far;
        }

        /// <summary>
        /// The trees and rocks of <paramref name="plan"/> on <paramref name="heightAt"/> (the land as laid, Unity x, z), under <paramref name="rules"/>. The nearest are kept
        /// when a cap is reached. The same plan gives the same list on every machine.
        /// </summary>
        public static List<Thing> Plan(PlaceLandscape.Plan plan, Func<double, double, double> heightAt, Rules rules = null)
        {
            var all = new List<Thing>();
            System.Collections.IEnumerator steps = PlanSteps(all, plan, heightAt, rules);
            while (steps.MoveNext()) { }
            return all;
        }

        /// <summary>The same into <paramref name="all"/>, about 20 ms of it a step (LoadSteps).</summary>
        public static System.Collections.IEnumerator PlanSteps(List<Thing> all, PlaceLandscape.Plan plan, Func<double, double, double> heightAt, Rules rules = null)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            rules = rules ?? new Rules();
            var trees = new List<Thing>();
            var rocks = new List<Thing>();
            PlaceLandscape.Recipe r = plan.Recipe;
            bool wantTrees = plan.Has(PlaceLandscape.Piece.Trees), wantRocks = plan.Has(PlaceLandscape.Piece.Rocks);
            if (!wantTrees && !wantRocks) yield break;
            int seed = plan.Seed;
            double inner = 0;
            for (int band = 0; band < rules.BandTo.Length; band++)
            {
                double outer = Math.Min(rules.Reach, rules.BandTo[band]), cell = rules.BandCell[band];
                if (outer <= inner) break;
                int cells = (int)Math.Ceiling(outer / cell);
                double area = cell * cell / 10000.0;
                for (int gz = -cells; gz < cells; gz++)
                    for (int gx = -cells; gx < cells; gx++)
                    {
                        if (gx == -cells && clock.ElapsedMilliseconds > 20) { yield return "landscape: some of the trees and rocks scattered"; clock.Restart(); }
                        double cx = (gx + 0.5) * cell, cz = (gz + 0.5) * cell;
                        double ring = Math.Max(Math.Abs(cx), Math.Abs(cz));
                        if (ring < inner || ring >= outer) continue;
                        double x = cx + (Unit(gx, gz, seed, band * 10 + 1) - 0.5) * cell, z = cz + (Unit(gx, gz, seed, band * 10 + 2) - 0.5) * cell;
                        if (!Free(plan, x, z, rules)) continue;
                        double slope = PlaceLandscape.Slope(heightAt, x, z, 3);
                        if (wantTrees)
                        {
                            double wood = WoodAt(r, seed, x, z);
                            bool inWood = wood > 1 - r.Woods;
                            double off = plan.OutOfLock(x, z), open = Math.Min(1, Math.Max(0, (off - rules.WoodFrom) / (rules.WoodFull - rules.WoodFrom)));
                            double expected = (inWood ? r.WoodDensity * open : r.LoneDensity * (0.33 + 0.67 * open)) * area * Math.Min(1, Math.Max(0, (rules.TreeSlope - slope) / 0.3));
                            int count = (int)Math.Floor(expected) + (Unit(gx, gz, seed, band * 10 + 3) < expected - Math.Floor(expected) ? 1 : 0);
                            for (int k = 0; k < count; k++)
                            {
                                double tx = k == 0 ? x : cx + (Unit(gx, gz, seed, band * 10 + 20 + k) - 0.5) * cell, tz = k == 0 ? z : cz + (Unit(gx, gz, seed, band * 10 + 40 + k) - 0.5) * cell;
                                if (k > 0 && !Free(plan, tx, tz, rules)) continue;
                                // (the wood's edge has the young and the shrubs; its heart the tall)
                                double[] weights = (double[])r.Kinds.Clone();
                                if (inWood && wood < 1 - r.Woods + 0.08) { weights[(int)Kind.Young] *= 2.5; weights[(int)Kind.Shrub] *= 2.5; }
                                Kind kind = Pick(weights, Unit(gx, gz, seed, band * 10 + 60 + k));
                                Thing tree = Make(kind, tx, tz, Unit(gx, gz, seed, band * 10 + 80 + k), Unit(gx, gz, seed, band * 10 + 100 + k));
                                // (next17: a broadleaf as tall as the place's own broad-leaved kind: Canton's camphor 12 to 20 m)
                                if (kind == Kind.Broad && r.BroadHeights != null)
                                    tree.Height = r.BroadHeights[0] + (r.BroadHeights[1] - r.BroadHeights[0]) * Unit(gx, gz, seed, band * 10 + 80 + k);
                                trees.Add(tree);
                                // (live3: the trunk's skirt of undergrowth)
                                if (IsTrunk(kind) && rules.SkirtShrubs > 0 && tx * tx + tz * tz < rules.SkirtReach * rules.SkirtReach)
                                {
                                    double want = rules.SkirtShrubs * (0.4 + 1.2 * Unit(gx, gz, seed, band * 10 + 120 + k));
                                    for (int s = 0; s < (int)Math.Round(want); s++)
                                    {
                                        double a = Unit(gx, gz, seed, 300 + k * 7 + s) * 2 * Math.PI, d = 1.2 + 2.3 * Unit(gx, gz, seed, 340 + k * 7 + s);
                                        double sx = tx + Math.Cos(a) * d, sz = tz + Math.Sin(a) * d;
                                        if (!Free(plan, sx, sz, rules)) continue;
                                        Thing shrub = Make(Kind.Shrub, sx, sz, Unit(gx, gz, seed, 380 + k * 7 + s), Unit(gx, gz, seed, 420 + k * 7 + s));
                                        shrub.Height *= 0.7 + 0.6 * Unit(gx, gz, seed, 460 + k * 7 + s);
                                        trees.Add(shrub);
                                    }
                                }
                            }
                        }
                        if (wantRocks)
                        {
                            double steep = Math.Min(2, Math.Max(0, (slope - rules.RockSlope * 0.5) / rules.RockSlope));
                            double expected = r.RockDensity * area * (0.08 + steep);
                            if (Unit(gx, gz, seed, band * 10 + 5) < expected)
                            {
                                // (a cluster: one rock and two to four smaller about it)
                                bool big = Unit(gx, gz, seed, band * 10 + 6) < 0.3 * steep;
                                rocks.Add(Make(big ? Kind.Boulder : Kind.Rock, x, z, Unit(gx, gz, seed, band * 10 + 7), Unit(gx, gz, seed, band * 10 + 8)));
                                int more = 2 + (int)(Unit(gx, gz, seed, band * 10 + 9) * 3);
                                for (int k = 0; k < more; k++)
                                {
                                    double a = Unit(gx, gz, seed, 200 + k) * 2 * Math.PI, d = 1.2 + Unit(gx, gz, seed, 220 + k) * 2.8;
                                    double rx = x + Math.Cos(a) * d, rz = z + Math.Sin(a) * d;
                                    if (!Free(plan, rx, rz, rules)) continue;
                                    Thing small = Make(Kind.Rock, rx, rz, Unit(gx, gz, seed, 240 + k), Unit(gx, gz, seed, 260 + k));
                                    small.Height *= 0.6;
                                    rocks.Add(small);
                                }
                            }
                        }
                    }
                inner = outer;
            }
            if (wantTrees && rules.PadShrubs > 0 && plan.Has(PlaceLandscape.Piece.Buildings))
            {
                // (live3: shrubs and bramble about the cottages, against their walls' ends and the garden's edge)
                int i = 0;
                foreach (PlaceLandscape.Pad pad in plan.Pads)
                {
                    i++;
                    for (int s = 0; s < rules.PadShrubs; s++)
                    {
                        double a = Unit(i, s, seed, 501) * 2 * Math.PI, reach = Math.Max(pad.HalfW, pad.HalfD) + 1.5 + 3 * Unit(i, s, seed, 502);
                        double sx = pad.X + Math.Cos(a) * reach, sz = pad.Z + Math.Sin(a) * reach;
                        if (PlaceDress.Kept(sx, sz, plan.HalfX, plan.HalfZ, rules.From) || plan.Wet(sx, sz, 2.5) || plan.OnPad(sx, sz, 0.5)) continue;
                        trees.Add(Make(Kind.Shrub, sx, sz, Unit(i, s, seed, 503), Unit(i, s, seed, 504)));
                    }
                }
            }
            if (wantRocks) Beds(plan, rocks, rules);
            Keep(trees, rules.MaxTrees);
            Keep(rocks, rules.MaxRocks);
            all.AddRange(trees);
            all.AddRange(rocks);
        }

        // (the boulders in the rivers' beds and at their edges, every 12 m or so, a third of the time)
        private static void Beds(PlaceLandscape.Plan plan, List<Thing> rocks, Rules rules)
        {
            if (!plan.Has(PlaceLandscape.Piece.Water)) return;
            int salt = 0;
            foreach (PlaceWater.River river in plan.Rivers)
            {
                for (int i = 1; i + 1 < river.X.Length; i += 3)
                {
                    salt++;
                    if (Unit(i, salt, plan.Seed, 300) > 0.35) continue;
                    if (Math.Max(Math.Abs(river.X[i]), Math.Abs(river.Z[i])) > rules.Reach) continue;
                    double tx = river.X[i + 1] - river.X[i - 1], tz = river.Z[i + 1] - river.Z[i - 1], l = Math.Sqrt(tx * tx + tz * tz);
                    double nx = -tz / l, nz = tx / l;
                    double side = Unit(i, salt, plan.Seed, 301) < 0.5 ? -1 : 1, across = side * (river.Half - 0.5 + Unit(i, salt, plan.Seed, 302) * 2.5);
                    double x = river.X[i] + nx * across, z = river.Z[i] + nz * across;
                    if (PlaceDress.Kept(x, z, plan.HalfX, plan.HalfZ, rules.From)) continue;
                    Thing t = Make(Unit(i, salt, plan.Seed, 303) < 0.4 ? Kind.Boulder : Kind.Rock, x, z, Unit(i, salt, plan.Seed, 304), Unit(i, salt, plan.Seed, 305));
                    rocks.Add(t);
                }
            }
        }

        // (a place free for a tree or a rock: past the keep by From and past the near planting, out of the water and off the pads)
        private static bool Free(PlaceLandscape.Plan plan, double x, double z, Rules rules) =>
            !PlaceDress.Kept(x, z, plan.HalfX, plan.HalfZ, rules.From) && x * x + z * z >= rules.NearReach * rules.NearReach
            && !plan.Wet(x, z, 2.5) && !plan.OnPad(x, z, 3) && !OnMound(plan, x, z);

        // (a fort's top kept clear: its wall and its yard)
        private static bool OnMound(PlaceLandscape.Plan plan, double x, double z)
        {
            foreach (PlaceLandscape.Mound m in plan.Mounds) if ((x - m.X) * (x - m.X) + (z - m.Z) * (z - m.Z) < m.Radius * m.Radius * 1.3) return true;
            return false;
        }

        private static Thing Make(Kind kind, double x, double z, double u, double turn)
        {
            double[] h = Heights[(int)kind];
            return new Thing { Kind = kind, X = x, Z = z, Height = h[0] + (h[1] - h[0]) * u, Turn = turn * 360 };
        }

        // (over a cap, the nearest kept)
        private static void Keep(List<Thing> things, int most)
        {
            if (things.Count <= most) return;
            things.Sort((a, b) => (a.X * a.X + a.Z * a.Z).CompareTo(b.X * b.X + b.Z * b.Z));
            things.RemoveRange(most, things.Count - most);
        }

        /// <summary>
        /// The trunks the camera arm keeps out of (ShowcaseForest.Posts' form: x and z in the source's axes (Unity's z turned over), radius, foot and top, m), of the
        /// trees within <paramref name="reach"/> m of the middle, each on <paramref name="heightAt"/>.
        /// </summary>
        public static List<double[]> Posts(IEnumerable<Thing> things, Func<double, double, double> heightAt, double reach)
        {
            var posts = new List<double[]>();
            foreach (Thing t in things)
            {
                if (!IsTrunk(t.Kind) || t.X * t.X + t.Z * t.Z > reach * reach) continue;
                double foot = heightAt(t.X, t.Z);
                posts.Add(new[] { t.X, -t.Z, Math.Min(1.6, 0.05 * t.Height + 0.15), foot, foot + t.Height });
            }
            return posts;
        }
    }
}
