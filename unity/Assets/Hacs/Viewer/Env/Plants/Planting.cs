using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;
using Hacs.Viewer.Land;

namespace Hacs.Viewer.Env.Plants
{
    /// <summary>A tree's own crown (trees.js envTreeCrown): shares of the tree's height.</summary>
    public struct Crown
    {
        public double Wide, Tall, At, Taper;
    }

    /// <summary>One planted tree (trees.js envPlantTrees): <c>Kind</c> indexes <see cref="PlantTables.Kinds"/>, <c>Lit</c> the sun reaching the crown past the hills.</summary>
    public sealed class PlantedTree
    {
        public int Kind;
        public double X, Y, Z, Height, Lit;
        internal bool HasCrown;
        internal Crown CrownOwn;
        /// <summary>The masses of foliage, made when the tree's cards are (PlantBuild.BuildTrees; trees.js `tree.masses`).</summary>
        public Mass[] Masses;
    }

    /// <summary>One rock (trees.js envPlantRocks): <c>Size</c> m, half its width.</summary>
    public sealed class PlantedRock
    {
        public double X, Y, Z, Size, Turn, Lit;
        public int Form;
    }

    /// <summary>Something standing on the ground that grass does not grow through and trees are not planted on (index.js envFootprints).</summary>
    public struct Footprint
    {
        public double X, Z, HalfX, HalfZ, Top;
    }

    /// <summary>A battle's wood-edge wall (a works wall of kind 'wood': a, b its ends [x, z], u its unit direction, length).</summary>
    public struct WoodWall
    {
        public double AX, AZ, BX, BZ, UX, UZ, Length;
    }

    /// <summary>A shadow laid on the near map (trees.js envTreeShadows, envRockShadows): a band (Round false) or a round.</summary>
    public struct MapShadow
    {
        public bool Round;
        public double X, Z, ToX, ToZ, Half, Tall;
        public double Radius, Depth, SunX, SunZ, Stretch;
        public bool HasOver;
        public double OverX, OverZ, OverRadius;
    }

    /// <summary>
    /// Where a place's trees and rocks stand (src/env/trees.js: envPlantTrees, envPlantWoodEdges, envPlantRocks, envTreeCrown, envTreeShadows,
    /// envRockShadows, envBuildSkyline's data). Ported in the JS's order of operations and order of draws from each seeded stream, so the same place
    /// gives the same list. <c>height</c> is the land's height function (L2's HeightField), <c>sun</c> the unit vector toward the sun.
    /// </summary>
    public static class Planting
    {
        // ---- the crown

        /// <summary>A tree's own crown: its kind's, or where the kind has `vary` one of the forms the kind grows in, from a hash of where it stands.</summary>
        public static Crown TreeCrown(PlantedTree tree)
        {
            if (tree.HasCrown) return tree.CrownOwn;
            TreeKind kind = PlantTables.Kinds[tree.Kind];
            CrownVary vary = kind.Vary;
            Crown made;
            if (vary == null)
            {
                made = new Crown { Wide = kind.CrownWide, Tall = kind.CrownTall, At = kind.CrownAt, Taper = 0.8 };
            }
            else
            {
                bool other = Hash(tree, 1) < vary.Other;
                double[] tallRange = other ? vary.OtherTall : vary.Tall;
                double[] wideRange = other ? vary.OtherWide : vary.Wide;
                double tall = kind.CrownTall * Pick(tallRange[0], tallRange[1], Hash(tree, 2));
                double top = kind.CrownAt + kind.CrownTall;
                double taper = other ? Pick(vary.Taper[2], vary.Taper[3], Hash(tree, 4)) : Pick(vary.Taper[0], vary.Taper[1], Hash(tree, 4));
                made = new Crown { Wide = kind.CrownWide * Pick(wideRange[0], wideRange[1], Hash(tree, 3)), Tall = tall, At = top - tall, Taper = taper };
            }
            tree.CrownOwn = made;
            tree.HasCrown = true;
            return made;
        }

        private static double Hash(PlantedTree tree, double salt)
        {
            double h = RoundedSin.Sin(tree.X * 12.9898 + tree.Z * 78.233 + salt * 37.719) * 43758.5453;
            return h - Math.Floor(h);
        }

        private static double Pick(double lo, double hi, double hash) => lo + (hi - lo) * hash;

        // ---- trees

        private static bool OnFootprint(List<Footprint> prints, double x, double z, double margin, double extra = 0)
        {
            for (int i = 0; i < prints.Count; i++)
                if (Math.Abs(x - prints[i].X) < prints[i].HalfX + margin + extra && Math.Abs(z - prints[i].Z) < prints[i].HalfZ + margin + extra) return true;
            return false;
        }

        /// <summary>Where a place's trees stand (envPlantTrees): stands, standards left in the rides, and what grows among the rocks of an outcrop.</summary>
        public static List<PlantedTree> PlantTrees(PlantPlace place, HeightField height, double[] sun, double keepOutX, double keepOutZ, List<Footprint> footprints)
        {
            var random = new EnvNoise.Generator(place.Seed * 977 + 3);
            var trees = new List<PlantedTree>();
            Ride[] rides = place.Rides;
            var rideCos = new double[rides.Length];
            var rideSin = new double[rides.Length];
            for (int r = 0; r < rides.Length; r++)
            {
                rideCos[r] = RoundedSin.Cos(rides[r].Azimuth);
                rideSin[r] = RoundedSin.Sin(rides[r].Azimuth);
            }
            foreach (TreeStand stand in place.Trees)
            {
                TreeKind kind = PlantTables.Kinds[stand.Kind];
                int planted = 0;
                for (int tries = 0; planted < stand.Count && tries < stand.Count * 30; tries++)
                {
                    double angle = random.Next() * Math.PI * 2;
                    double radius = Math.Sqrt(stand.From * stand.From + random.Next() * (stand.To * stand.To - stand.From * stand.From));
                    double x = RoundedSin.Cos(angle) * radius;
                    double z = RoundedSin.Sin(angle) * radius;
                    double chance = random.Next();
                    double size = random.Next();
                    double clear = kind.HeightHi > 4 ? 4 : 1;
                    if (kind.HeightHi > PlantTables.TreesUnderfoot && Math.Abs(x) < keepOutX + clear && Math.Abs(z) < keepOutZ + clear) continue;
                    bool inRide = false;
                    for (int r = 0; r < rides.Length && !inRide; r++)
                    {
                        double along = x * rideCos[r] + z * rideSin[r];
                        inRide = along > 0 && along < rides[r].Length && Math.Abs(z * rideCos[r] - x * rideSin[r]) < rides[r].Width * (0.5 + 0.33 * (size - 0.5));
                    }
                    if (inRide) continue;
                    if (chance > 1 - stand.Clump + stand.Clump * EnvTerrain.WoodsAt(x, z, place.Seed)) continue;
                    if (OnFootprint(footprints, x, z, 2.5)) continue;
                    double y = height.At(x, z);
                    double tall = kind.HeightLo + (kind.HeightHi - kind.HeightLo) * size;
                    trees.Add(new PlantedTree { Kind = stand.Kind, X = x, Y = y, Z = z, Height = tall, Lit = EnvTerrain.SunPast(height, sun, x, y + tall * kind.CrownAt, z) });
                    planted++;
                }
            }
            // Standards: the trees left standing where a ride was cut, from a stream of their own.
            var left = new EnvNoise.Generator(place.Seed * 977 + 47);
            for (int r = 0; r < rides.Length; r++)
            {
                Ride ride = rides[r];
                TreeKind kind = PlantTables.Kinds[ride.Kind];
                for (int standard = 0; standard < ride.Standards; standard++)
                {
                    double along = left.Next() * ride.Length;
                    double across = (left.Next() - 0.5) * ride.Width;
                    double tall = kind.HeightLo + (kind.HeightHi - kind.HeightLo) * (0.5 + 0.5 * left.Next());
                    double x = along * rideCos[r] - across * rideSin[r];
                    double z = along * rideSin[r] + across * rideCos[r];
                    if (Math.Abs(x) < keepOutX + 4 && Math.Abs(z) < keepOutZ + 4) continue;
                    if (OnFootprint(footprints, x, z, 2.5)) continue;
                    double y = height.At(x, z);
                    trees.Add(new PlantedTree { Kind = ride.Kind, X = x, Y = y, Z = z, Height = tall, Lit = EnvTerrain.SunPast(height, sun, x, y + tall * kind.CrownAt, z) });
                }
            }
            // What grows among the rocks of an outcrop (a stream of its own).
            var among = new EnvNoise.Generator(place.Seed * 977 + 31);
            foreach (Outcrop outcrop in place.Outcrops)
            {
                int[] kinds = outcrop.Kinds;
                for (int plant = 0; plant < outcrop.Plants; plant++)
                {
                    int kindIndex = kinds[plant % kinds.Length];
                    TreeKind kind = PlantTables.Kinds[kindIndex];
                    double angle = among.Next() * Math.PI * 2;
                    double radius = Math.Sqrt(among.Next()) * outcrop.Radius;
                    double x = outcrop.AtX + RoundedSin.Cos(angle) * radius;
                    double z = outcrop.AtZ + RoundedSin.Sin(angle) * radius;
                    double tall = kind.HeightLo + (kind.HeightHi - kind.HeightLo) * among.Next();
                    if (Math.Abs(x) < keepOutX + 1 && Math.Abs(z) < keepOutZ + 1) continue;
                    double y = height.At(x, z);
                    trees.Add(new PlantedTree { Kind = kindIndex, X = x, Y = y, Z = z, Height = tall, Lit = EnvTerrain.SunPast(height, sun, x, y + tall, z) });
                }
            }
            return trees;
        }

        /// <summary>The trees of a battle's wood edges, in the place's own trees (envPlantWoodEdges).</summary>
        public static List<PlantedTree> PlantWoodEdges(PlantPlace place, List<WoodWall> walls, HeightField height, double[] sun)
        {
            var trees = new List<PlantedTree>();
            if (walls.Count == 0) return trees;
            var random = new EnvNoise.Generator(place.Seed * 977 + 61);
            var near = new List<TreeStand>();
            foreach (TreeStand stand in place.Trees) if (stand.From < PlantTables.WoodEdgeNear) near.Add(stand);

            // pick(low): one of the place's near kinds, as often as it is planted there.
            Func<bool, int> pick = low =>
            {
                var kinds = new List<TreeStand>();
                foreach (TreeStand stand in near) if ((PlantTables.Kinds[stand.Kind].HeightHi > 4) != low) kinds.Add(stand);
                double total = 0;
                foreach (TreeStand stand in kinds) total += stand.Count;
                double at = random.Next() * total;
                foreach (TreeStand stand in kinds)
                {
                    at -= stand.Count;
                    if (at <= 0) return stand.Kind;
                }
                return kinds.Count > 0 ? kinds[kinds.Count - 1].Kind : -1;
            };
            Action<int, double, double, double> plant = (kind, x, z, size) =>
            {
                if (kind < 0) return;
                TreeKind own = PlantTables.Kinds[kind];
                double y = height.At(x, z);
                double tall = own.HeightLo + (own.HeightHi - own.HeightLo) * size;
                trees.Add(new PlantedTree { Kind = kind, X = x, Y = y, Z = z, Height = tall, Lit = EnvTerrain.SunPast(height, sun, x, y + tall * own.CrownAt, z) });
            };
            foreach (WoodWall wall in walls)
            {
                double midX = (wall.AX + wall.BX) / 2;
                double midZ = (wall.AZ + wall.BZ) / 2;
                double outX = -wall.UZ, outZ = wall.UX;
                if (outX * -midX + outZ * -midZ > 0)
                {
                    outX = -outX;
                    outZ = -outZ;
                }
                for (int row = 0; row < PlantTables.WoodEdgeRows; row++)
                {
                    for (double t = random.Next() * PlantTables.WoodEdgeEvery; t < wall.Length; t += PlantTables.WoodEdgeEvery * (0.7 + random.Next() * 0.6))
                    {
                        double back = PlantTables.WoodEdgeFirst + row * PlantTables.WoodEdgeDepth + random.Next() * PlantTables.WoodEdgeScatter;
                        int kind = pick(false);
                        double x = wall.AX + wall.UX * t + outX * back + (random.Next() - 0.5) * PlantTables.WoodEdgeScatter;
                        double z = wall.AZ + wall.UZ * t + outZ * back;
                        plant(kind, x, z, random.Next());
                    }
                }
                for (double t = random.Next() * PlantTables.WoodEdgeUnder; t < wall.Length; t += PlantTables.WoodEdgeUnder * (0.6 + random.Next() * 0.8))
                {
                    double back = random.Next() * PlantTables.WoodEdgeFirst;
                    int kind = pick(true);
                    double x = wall.AX + wall.UX * t + outX * back;
                    double z = wall.AZ + wall.UZ * t + outZ * back;
                    plant(kind, x, z, random.Next());
                }
            }
            return trees;
        }

        // ---- rocks

        /// <summary>Where a place's rocks lie (envPlantRocks): its stands, and the knots of its outcrops.</summary>
        public static List<PlantedRock> PlantRocks(PlantPlace place, HeightField height, double[] sun, double keepOutX, double keepOutZ, List<Footprint> footprints)
        {
            var random = new EnvNoise.Generator(place.Seed * 1553 + 11);
            var small = new EnvNoise.Generator(place.Seed * 1553 + 57);
            var rocks = new List<PlantedRock>();
            int forms = PlantTables.RockForms.Length;
            Func<double, double, double, bool> lay = (x, z, size) =>
            {
                if (size > PlantTables.RocksUnderfoot && Math.Abs(x) < keepOutX + 1 + size && Math.Abs(z) < keepOutZ + 1 + size) return false;
                if (OnFootprint(footprints, x, z, 1, size)) return false;
                double y = height.At(x, z);
                int form = (int)Math.Floor(random.Next() * forms);
                double turn = random.Next() * Math.PI * 2;
                rocks.Add(new PlantedRock { X = x, Y = y, Z = z, Size = size, Form = form, Turn = turn, Lit = EnvTerrain.SunPast(height, sun, x, y + size, z) });
                return true;
            };
            foreach (RockStand stand in place.Rocks)
            {
                int laid = 0;
                EnvNoise.Generator next = stand.SizeHi <= PlantTables.RocksUnderfoot ? small : random;
                for (int tries = 0; laid < stand.Count && tries < stand.Count * 30; tries++)
                {
                    double angle = next.Next() * Math.PI * 2;
                    double radius = Math.Sqrt(stand.From * stand.From + next.Next() * (stand.To * stand.To - stand.From * stand.From));
                    double x = RoundedSin.Cos(angle) * radius;
                    double z = RoundedSin.Sin(angle) * radius;
                    double chance = next.Next();
                    double size = stand.SizeLo + (stand.SizeHi - stand.SizeLo) * JsMath.Pow(next.Next(), 2.2);
                    if (chance > 1 - stand.Clump + stand.Clump * EnvTerrain.WoodsAt(x + 311, z - 173, place.Seed)) continue;
                    if (lay(x, z, size)) laid++;
                }
            }
            foreach (Outcrop outcrop in place.Outcrops)
            {
                for (int rock = 0; rock < outcrop.Rocks; rock++)
                {
                    double angle = random.Next() * Math.PI * 2;
                    double radius = Math.Sqrt(random.Next()) * outcrop.Radius;
                    double x = outcrop.AtX + RoundedSin.Cos(angle) * radius;
                    double z = outcrop.AtZ + RoundedSin.Sin(angle) * radius;
                    double size = outcrop.SizeLo + (outcrop.SizeHi - outcrop.SizeLo) * JsMath.Pow(random.Next(), 1.5);
                    lay(x, z, size);
                }
            }
            return rocks;
        }

        // ---- shadows laid on the near map

        /// <summary>The shadows rocks lay on the near map (envRockShadows).</summary>
        public static List<MapShadow> RockShadows(List<PlantedRock> rocks, double[] sun)
        {
            double reach = PlantTables.MapHalf * 1.2;
            double flat = JsMath.Hypot(sun[0], sun[2]);
            if (flat == 0) flat = 1;
            double slant = Math.Min(PlantTables.SlantMost, 1 / Math.Max(0.05, sun[1] / flat));
            var shadows = new List<MapShadow>();
            foreach (PlantedRock rock in rocks)
            {
                if (Math.Abs(rock.X) > reach || Math.Abs(rock.Z) > reach || rock.Lit <= 0) continue;
                double tall = rock.Size * PlantTables.RockForms[rock.Form].Scale[1] * 2 * (1 - PlantTables.RockSink);
                shadows.Add(new MapShadow { X = rock.X, Z = rock.Z, ToX = rock.X - (sun[0] / flat) * tall * slant, ToZ = rock.Z - (sun[2] / flat) * tall * slant, Half = rock.Size * 0.75, Tall = tall });
            }
            return shadows;
        }

        /// <summary>The shadows a place's trees lay on the near map: each trunk below its crown as a band, and three rounds up each crown (envTreeShadows).</summary>
        public static List<MapShadow> TreeShadows(List<PlantedTree> trees, double[] sun)
        {
            var shadows = new List<MapShadow>();
            double reach = PlantTables.MapHalf * 1.2;
            double flat = JsMath.Hypot(sun[0], sun[2]);
            if (flat == 0) flat = 1;
            double slant = Math.Min(PlantTables.SlantMost, 1 / Math.Max(0.05, sun[1] / flat));
            double[] parts = { -0.6, 0, 0.6 };
            foreach (PlantedTree tree in trees)
            {
                if (Math.Abs(tree.X) > reach || Math.Abs(tree.Z) > reach || tree.Lit <= 0) continue;
                TreeKind kind = PlantTables.Kinds[tree.Kind];
                Crown crown = TreeCrown(tree);
                double bare = tree.Height * Math.Max(0, crown.At - crown.Tall * 0.8);
                if (bare > 0.5) shadows.Add(new MapShadow { X = tree.X, Z = tree.Z, ToX = tree.X - (sun[0] / flat) * bare * slant, ToZ = tree.Z - (sun[2] / flat) * bare * slant, Half = tree.Height * kind.Trunk, Tall = bare });
                foreach (double part in parts)
                {
                    double up = tree.Height * (crown.At + crown.Tall * part);
                    var round = new MapShadow
                    {
                        Round = true,
                        X = tree.X - (sun[0] / flat) * up * slant,
                        Z = tree.Z - (sun[2] / flat) * up * slant,
                        Radius = tree.Height * crown.Wide * (part == 0 ? 1.15 : 0.9),
                        Depth = PlantTables.CrownShadow,
                        SunX = sun[0] / flat,
                        SunZ = sun[2] / flat,
                        Stretch = JsMath.Hypot(1, slant),
                    };
                    if (part == 0)
                    {
                        round.HasOver = true;
                        round.OverX = tree.X;
                        round.OverZ = tree.Z;
                        round.OverRadius = tree.Height * crown.Wide * 1.3;
                    }
                    shadows.Add(round);
                }
            }
            return shadows;
        }

        // ---- what stands round the floor

        /// <summary>
        /// What stands round the floor, as the floor's standing water sees it (envBuildSkyline): for each way round the compass, how high the crowns and
        /// roofs stand over the horizon from the centre, as the red byte of ENV.terrain.skyline texels (alpha 255). Returns skyline * 4 bytes (rgba).
        /// </summary>
        public static byte[] BuildSkyline(List<PlantedTree> trees, List<Footprint> footprints)
        {
            int skyline = PlantTables.Skyline;
            double most = PlantTables.SkylineMost;
            int lines = skyline * 4;
            var tangent = new float[lines];
            Action<double, double, double, double> stand = (x, z, halfWide, top) =>
            {
                double distance = JsMath.Hypot(x, z);
                if (distance < 1 || top <= 0) return;
                double reach = JsMath.Atan(halfWide / distance);
                double middle = JsMath.Atan2(z, x);
                int first = (int)Math.Ceiling(((middle - reach + Math.PI) / (Math.PI * 2)) * lines - 0.5);
                int last = (int)Math.Floor(((middle + reach + Math.PI) / (Math.PI * 2)) * lines - 0.5);
                for (int line = first; line <= last; line++)
                {
                    int slot = ((line % lines) + lines) % lines;
                    tangent[slot] = (float)Math.Max(tangent[slot], top / distance);
                }
            };
            foreach (PlantedTree tree in trees)
            {
                Crown crown = TreeCrown(tree);
                stand(tree.X, tree.Z, tree.Height * crown.Wide, tree.Y + tree.Height * (crown.At + crown.Tall));
            }
            foreach (Footprint print in footprints) stand(print.X, print.Z, Math.Max(print.HalfX, print.HalfZ), print.Top);
            var data = new byte[skyline * 4];
            for (int texel = 0; texel < skyline; texel++)
            {
                double mean = ((double)tangent[texel * 4] + tangent[texel * 4 + 1] + tangent[texel * 4 + 2] + tangent[texel * 4 + 3]) / 4;
                data[texel * 4] = (byte)Math.Floor(Math.Min(1, mean / most) * 255 + 0.5);
                data[texel * 4 + 3] = 255;
            }
            return data;
        }
    }
}
