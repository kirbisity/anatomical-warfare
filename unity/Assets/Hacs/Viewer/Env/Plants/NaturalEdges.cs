using System;
using System.Collections.Generic;
using Hacs.Viewer.Land;

namespace Hacs.Viewer.Env.Plants
{
    /// <summary>
    /// The natural edges of a fought floor the viewer draws (the owner, 2026-12-18: "try not put fences around, use body of water, trees or others"): where the web
    /// fenced the field with a rail, the floor's bounds are marked by what grows at a field's edge, in the place's own trees. Each side is one of:
    /// <list type="bullet">
    /// <item><see cref="Side.Wood"/>: a wood's edge, three ragged rows of the place's tall kind with an understory of shrubs and docks before it (reads as impassable);</item>
    /// <item><see cref="Side.Hedge"/>: a thick hedgerow of shrubs on a bramble and bracken foot, a standard tree left in it every so often;</item>
    /// <item><see cref="Side.Scrub"/>: a scrubby bank, clumps of shrubs and bracken among scattered rocks;</item>
    /// <item><see cref="Side.Rocks"/>: a band of boulders and stones with tufts among them (the steppe's and the desert's edge, where nothing tall grows).</item>
    /// </list>
    /// The tall wood stands on the sides away from the start camera (the JS rig's yaw -0.5: +x and -z in the JS's axes look on), the low edges on the sides it looks
    /// across, so the fight is never hidden behind a wall of crowns. Which low edge and where the wood opens into a bay of hedge is picked by the place and the floor's
    /// size, so two places (or two sizes of one) do not have the same ring. Everything stands outside the floor and the margin the sim reads (EnvLie.Margin): decoration
    /// only, no solids; the bounds are the sim's, untouched. Planted with the place's own trees (PlantScene), drawn instanced by PlantField with the rest.
    /// Axes are the JS's (as Planting's).
    /// </summary>
    public static class NaturalEdges
    {
        public enum Side { Wood, Hedge, Scrub, Rocks }

        /// <summary>How far past the floor's edge (m, beyond the sim's margin) the edge's first plants stand.</summary>
        public const double Gap = 1.5;

        /// <summary>The kinds an edge is planted in, per place: a tall tree (-1: none, the wood's sides are scrub), a shrub, low cover at the foot, a fern or tuft;
        /// and the sides' edges where the place's history gives them (null: the start camera's rule, <see cref="SidesFor"/>).</summary>
        private sealed class Kinds { public int Tall, Shrub, Foot, Fern; public Side[] Sides; public double Rocks = 0.7; }

        // (PlantTables.KindNames: broadleaf 0, pine 1, shrub 2, dock 3, rosette 4, bunch 5, thorn 6, bracken 7, olive 8, banyan 9, camphor 10, bamboo 11, autumn 12)
        private static readonly Dictionary<string, Kinds> Places = new Dictionary<string, Kinds>
        {
            // the field (Brittany, Lombardy, the Hungarian plain, Nanjing's outskirts): a pasture's hedges and broadleaf woods
            ["field"] = new Kinds { Tall = 0, Shrub = 2, Foot = 3, Fern = 7 },
            // the meadow (bouts, custom): a village green on a down among wooded ridges: hedgerows on the sides the camera looks across, the down's wood behind
            ["meadow"] = new Kinds { Tall = 0, Shrub = 2, Foot = 3, Fern = 7 },
            // Agincourt, 1415: the ploughed field between the woods of Azincourt and Tramecourt (the sim's own wood edges close in on its flanks, ±z); hedges at its ends
            ["agincourt"] = new Kinds { Tall = 0, Shrub = 2, Foot = 3, Fern = 3, Sides = new[] { Side.Wood, Side.Wood, Side.Scrub, Side.Hedge } },
            // the Catalaunian Plains, 451: open chalk downland: banks of hawthorn scrub and chalk stones, a hedge on the far side
            ["catalaunian"] = new Kinds { Tall = 0, Shrub = 2, Foot = 3, Fern = 7, Rocks = 0.9, Sides = new[] { Side.Scrub, Side.Hedge, Side.Scrub, Side.Scrub } },
            // Cerignola, 1503: Apulia's olive groves on the slope behind, scrub before them
            ["cerignola"] = new Kinds { Tall = 8, Shrub = 2, Foot = 3, Fern = 7 },
            // the plain (the legion, Otumba): a dry upland steppe: bands of stones and low scrub
            ["plain"] = new Kinds { Tall = -1, Shrub = 2, Foot = 6, Fern = 5, Rocks = 0.9, Sides = new[] { Side.Rocks, Side.Scrub, Side.Rocks, Side.Scrub } },
            // Mobei, 119 BC: the Gobi's gravel steppe: bands of stones with thorn and bunch grass
            ["mobei"] = new Kinds { Tall = -1, Shrub = 6, Foot = 5, Fern = 5, Sides = new[] { Side.Rocks, Side.Rocks, Side.Rocks, Side.Rocks } },
            // Carrhae, 53 BC: the Harran plain: stone and thorn
            ["carrhae"] = new Kinds { Tall = -1, Shrub = 6, Foot = 5, Fern = 6, Sides = new[] { Side.Rocks, Side.Scrub, Side.Rocks, Side.Rocks } },
            // the Pearl River's heights, 1841: bamboo groves round the village fields, scrub before them (the paddies beyond, PlaceDress)
            ["pearlRiver"] = new Kinds { Tall = 11, Shrub = 2, Foot = 3, Fern = 7 },
            // Sarhu, 1619: the pine and larch of Liaodong's hills, thaw scrub before them
            ["sarhu"] = new Kinds { Tall = 1, Shrub = 2, Foot = 7, Fern = 7 },
        };

        /// <summary>Whether the place has natural edges (its floor marked by them, not a rail).</summary>
        public static bool Has(string place) => place != null && Places.ContainsKey(place);

        /// <summary>The four sides' edges for a floor (0: JS -z, 1: JS +z, 2: JS -x, 3: JS +x).</summary>
        public static Side[] SidesFor(string place, double halfX, double halfZ)
        {
            if (place != null && Places.TryGetValue(place, out Kinds own) && own.Sides != null) return (Side[])own.Sides.Clone();
            uint h = Hash(place, halfX, halfZ);
            // the start camera looks across sides 0 and 3: low edges there, one a hedge and one a bank of scrub, which by the hash
            bool hedgeFirst = (h & 1) == 0;
            return new[] { hedgeFirst ? Side.Hedge : Side.Scrub, Side.Wood, Side.Wood, hedgeFirst ? Side.Scrub : Side.Hedge };
        }

        /// <summary>Plant the edges of <paramref name="place"/>'s floor (half sizes, m) on <paramref name="height"/>, lit by <paramref name="sun"/>; appended to the lists.</summary>
        public static void Plant(string place, double halfX, double halfZ, HeightField height, double[] sun, List<PlantedTree> trees, List<PlantedRock> rocks)
        {
            if (!Has(place)) return;
            Kinds k = Places[place];
            uint seed = Hash(place, halfX, halfZ);
            var random = new EnvNoise.Generator(seed);
            Side[] sides = SidesFor(place, halfX, halfZ);
            double edgeX = halfX + EnvLie.Margin + Gap, edgeZ = halfZ + EnvLie.Margin + Gap;
            // a bay: one wood side opens for a stretch into hedge (where on it, by the hash)
            int baySide = (seed & 2) == 0 ? 1 : 2;
            double bayAt = random.Next() * 0.6 + 0.2, bayWide = 0.18 + random.Next() * 0.12;
            for (int s = 0; s < 4; s++)
            {
                // the line: from a to b along the side, `out` pointing away from the floor; run past the corners so the sides meet
                bool alongX = s < 2;
                double sign = s % 2 == 0 ? -1 : 1;
                double half = (alongX ? edgeX : edgeZ) + 8;
                double ox = alongX ? 0 : sign, oz = alongX ? sign : 0;
                double cx = ox * edgeX, cz = oz * edgeZ;
                double ux = alongX ? 1 : 0, uz = alongX ? 0 : 1;
                for (double t = -half; t <= half;)
                {
                    double share = (t + half) / (2 * half);
                    Side side = sides[s];
                    if (side == Side.Wood && s == baySide && Math.Abs(share - bayAt) < bayWide / 2) side = Side.Hedge;
                    if (side == Side.Wood && k.Tall < 0) side = Side.Scrub;
                    double step = Step(side, random);
                    // (the line wanders outward a few metres, so an edge is not ruled straight)
                    double wander = EnvNoise.At(t / 26.0 + s * 7.3, (seed % 997) / 61.0, 2) * 3.2;
                    double x0 = cx + ux * t + ox * wander, z0 = cz + uz * t + oz * wander;
                    switch (side)
                    {
                        case Side.Wood: Wood(k, x0, z0, ox, oz, step, random, height, sun, trees, halfX, halfZ); break;
                        case Side.Hedge: Hedge(k, x0, z0, ox, oz, step, random, height, sun, trees, halfX, halfZ); break;
                        case Side.Rocks: Boulders(k, x0, z0, ox, oz, step, random, height, sun, trees, rocks, halfX, halfZ); break;
                        default: Scrub(k, x0, z0, ox, oz, step, random, height, sun, trees, rocks, halfX, halfZ); break;
                    }
                    t += step;
                }
            }
        }

        private static double Step(Side side, EnvNoise.Generator random) =>
            side == Side.Wood ? 4.6 + random.Next() * 1.6 : side == Side.Hedge ? 2.0 + random.Next() * 0.6 : side == Side.Rocks ? 2.2 + random.Next() * 1.2 : 2.6 + random.Next() * 1.4;

        // a wood's edge: the understory first, then three ragged rows of tall trees, the back rows sparser
        private static void Wood(Kinds k, double x, double z, double ox, double oz, double step, EnvNoise.Generator r, HeightField h, double[] sun, List<PlantedTree> trees, double hx, double hz)
        {
            double ax = oz, az = ox; // along the side (either way: the scatter is symmetric)
            Plant(k.Shrub, x + ax * (r.Next() - 0.5) * step + ox * (0.3 + r.Next() * 1.2), z + az * (r.Next() - 0.5) * step + oz * (0.3 + r.Next() * 1.2), 0.3 + 0.7 * r.Next(), h, sun, trees, hx, hz);
            if (r.Next() < 0.8) Plant(k.Foot, x + ax * (r.Next() - 0.5) * step + ox * r.Next() * 0.8, z + az * (r.Next() - 0.5) * step + oz * r.Next() * 0.8, r.Next(), h, sun, trees, hx, hz);
            for (int row = 0; row < 3; row++)
            {
                if (row > 0 && r.Next() < 0.25 * row) continue;
                double back = 3.2 + row * 4.6 + r.Next() * 1.8;
                double along = (r.Next() - 0.5) * step * 0.9;
                Plant(k.Tall, x + ax * along + ox * back, z + az * along + oz * back, 0.35 + 0.65 * r.Next(), h, sun, trees, hx, hz);
            }
        }

        // a hedgerow: a line of shrubs on a foot of docks and bracken, now and then a standard tree grown out of it
        private static void Hedge(Kinds k, double x, double z, double ox, double oz, double step, EnvNoise.Generator r, HeightField h, double[] sun, List<PlantedTree> trees, double hx, double hz)
        {
            double ax = oz, az = ox;
            double back = 0.8 + r.Next() * 0.6;
            Plant(k.Shrub, x + ax * (r.Next() - 0.5) * 0.6 + ox * back, z + az * (r.Next() - 0.5) * 0.6 + oz * back, 0.55 + 0.45 * r.Next(), h, sun, trees, hx, hz);
            if (r.Next() < 0.45) Plant(k.Shrub, x + ox * (back + 1.3), z + oz * (back + 1.3), 0.4 + 0.6 * r.Next(), h, sun, trees, hx, hz);
            Plant(r.Next() < 0.6 ? k.Fern : k.Foot, x + ax * (r.Next() - 0.5) * step + ox * r.Next() * 0.5, z + az * (r.Next() - 0.5) * step + oz * r.Next() * 0.5, r.Next(), h, sun, trees, hx, hz);
            if (r.Next() < 0.09) Plant(k.Tall, x + ox * (back + 0.6), z + oz * (back + 0.6), 0.5 + 0.5 * r.Next(), h, sun, trees, hx, hz);
        }

        // a bank of scrub: clumps (by noise) of shrubs and bracken, rocks among them
        private static void Scrub(Kinds k, double x, double z, double ox, double oz, double step, EnvNoise.Generator r, HeightField h, double[] sun, List<PlantedTree> trees, List<PlantedRock> rocks, double hx, double hz)
        {
            double ax = oz, az = ox;
            double clump = EnvNoise.At(x / 11.0 + 5.3, z / 11.0 + 2.1, 2);
            for (int n = 0; n < 3; n++)
            {
                double back = r.Next() * 5.0;
                double px = x + ax * (r.Next() - 0.5) * step + ox * back, pz = z + az * (r.Next() - 0.5) * step + oz * back;
                double pick = r.Next();
                if (pick < 0.25 + 0.5 * clump) Plant(k.Shrub, px, pz, 0.2 + 0.8 * r.Next(), h, sun, trees, hx, hz);
                else if (pick < 0.85) Plant(k.Fern, px, pz, r.Next(), h, sun, trees, hx, hz);
            }
            if (r.Next() < k.Rocks)
            {
                double back = r.Next() * 4.0, size = 0.25 + Math.Pow(r.Next(), 1.8) * 0.9;
                double px = x + ax * (r.Next() - 0.5) * step + ox * (back + size), pz = z + az * (r.Next() - 0.5) * step + oz * (back + size);
                Lay(px, pz, size, (int)Math.Floor(r.Next() * PlantTables.RockForms.Length), r.Next() * Math.PI * 2, h, sun, rocks, hx, hz);
            }
        }

        // a band of boulders: two or three rocks a step, some large, tufts of the ground's kinds among them
        private static void Boulders(Kinds k, double x, double z, double ox, double oz, double step, EnvNoise.Generator r, HeightField h, double[] sun, List<PlantedTree> trees, List<PlantedRock> rocks, double hx, double hz)
        {
            double ax = oz, az = ox;
            int n = 2 + (r.Next() < 0.5 ? 1 : 0);
            for (int i = 0; i < n; i++)
            {
                double size = 0.3 + Math.Pow(r.Next(), 1.6) * 1.5, back = r.Next() * 5.0 + size;
                Lay(x + ax * (r.Next() - 0.5) * step + ox * back, z + az * (r.Next() - 0.5) * step + oz * back, size, (int)Math.Floor(r.Next() * PlantTables.RockForms.Length), r.Next() * Math.PI * 2, h, sun, rocks, hx, hz);
            }
            for (int i = 0; i < 2; i++)
                Plant(r.Next() < 0.5 ? k.Fern : k.Shrub, x + ax * (r.Next() - 0.5) * step + ox * r.Next() * 5.0, z + az * (r.Next() - 0.5) * step + oz * r.Next() * 5.0, r.Next(), h, sun, trees, hx, hz);
        }

        private static bool Inside(double x, double z, double hx, double hz, double extra) =>
            Math.Abs(x) < hx + EnvLie.Margin + extra && Math.Abs(z) < hz + EnvLie.Margin + extra;

        private static void Plant(int kind, double x, double z, double size, HeightField h, double[] sun, List<PlantedTree> trees, double hx, double hz)
        {
            if (kind < 0 || Inside(x, z, hx, hz, 0.5)) return;
            TreeKind own = PlantTables.Kinds[kind];
            double y = h.At(x, z);
            double tall = own.HeightLo + (own.HeightHi - own.HeightLo) * size;
            trees.Add(new PlantedTree { Kind = kind, X = x, Y = y, Z = z, Height = tall, Lit = EnvTerrain.SunPast(h, sun, x, y + tall * own.CrownAt, z) });
        }

        private static void Lay(double x, double z, double size, int form, double turn, HeightField h, double[] sun, List<PlantedRock> rocks, double hx, double hz)
        {
            if (Inside(x, z, hx, hz, 0.5 + size)) return;
            double y = h.At(x, z);
            rocks.Add(new PlantedRock { X = x, Y = y, Z = z, Size = size, Form = form, Turn = turn, Lit = EnvTerrain.SunPast(h, sun, x, y + size, z) });
        }

        private static uint Hash(string place, double halfX, double halfZ)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char c in place ?? "") h = (h ^ c) * 16777619u;
                h = (h ^ (uint)Math.Round(halfX * 10)) * 16777619u;
                h = (h ^ (uint)Math.Round(halfZ * 10)) * 16777619u;
                return h;
            }
        }
    }
}
