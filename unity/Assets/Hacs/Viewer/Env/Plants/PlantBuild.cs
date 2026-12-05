using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;
using Hacs.Viewer.Land;

namespace Hacs.Viewer.Env.Plants
{
    /// <summary>One mass of foliage a tree carries (trees.js envCrownMasses): shares of the tree's height from its foot; <c>From</c> where the limb that carries it leaves the trunk.</summary>
    public struct Mass
    {
        public double X, Y, Z, Radius, Flat, FromX, FromY, FromZ;
    }

    /// <summary>One distance band of trees, as arrays of float32 four to an instance (trees.js envBuildTrees): the leaf cards and, where the band draws them, the wood.</summary>
    public sealed class TreeBand
    {
        /// <summary>The band's index in <see cref="PlantTables.Bands"/>.</summary>
        public int Order;
        public int Cards;
        /// <summary>The card size's growth over the nearest band's (a fewer cards are larger ones).</summary>
        public double Grow;
        /// <summary>aTree (foot x, y, z; height), aCard (middle from the foot m; size m), aShell (facing; depth), aTint (colour; atlas tile + sun share): cards * 4 floats each, in the shuffled order.</summary>
        public float[] ATree, ACard, AShell, ATint;
        public int Woods;
        /// <summary>aTree, aFrom (start m from the foot; radius), aTo, aBark (colour; sun share): Woods * 4 floats each.</summary>
        public float[] BTree, BFrom, BTo, BBark;
    }

    /// <summary>All the rocks as one mesh, each face flat (trees.js envBuildRocks): positions (3), aRock (4: colour and sun share), aUp (1) and the flat normals (3), per vertex, in the JS's axes.</summary>
    public sealed class RockMesh
    {
        public int Vertices;
        public float[] Position, ARock, AUp, Normal;
    }

    /// <summary>One ring of grass roots (grass.js envBuildGrass): [x, z, r1, r2] per blade, laid down cell by cell.</summary>
    public sealed class GrassRing
    {
        public int Count;
        public float[] Roots;
    }

    /// <summary>
    /// The instance data of the trees, rocks and grass (src/env/trees.js envBuildTrees, envBuildRocks and their helpers, src/env/grass.js envBuildGrass),
    /// ported in the JS's order of operations and of draws, with float32 where the JS stores a Float32Array. No engine types: the Unity side
    /// (PlantRenderer) uploads these arrays as they are.
    /// </summary>
    public static class PlantBuild
    {
        // THREE.Color r128 (no colour management): a hex's channels over 255; lerp is r += (c.r - r) * alpha.
        private struct Rgb
        {
            public double R, G, B;
            public static Rgb Hex(int hex) => new Rgb { R = ((hex >> 16) & 255) / 255.0, G = ((hex >> 8) & 255) / 255.0, B = (hex & 255) / 255.0 };
            public Rgb Lerp(Rgb to, double alpha) => new Rgb { R = R + (to.R - R) * alpha, G = G + (to.G - G) * alpha, B = B + (to.B - B) * alpha };
        }

        // ---- the crown

        /// <summary>The masses of foliage one tree carries (envCrownMasses).</summary>
        public static Mass[] CrownMasses(TreeKind kind, EnvNoise.Generator random, Crown crown)
        {
            var masses = new List<Mass>();
            if (kind.Boughs)
            {
                for (int bough = 0; bough < kind.Limbs; bough++)
                {
                    double u = (bough + 0.2 + 0.6 * random.Next()) / kind.Limbs;
                    double angle = bough * 2.39996 + random.Next() * 0.8;
                    double reach = crown.Wide * (0.08 + JsMath.Pow(1 - u, crown.Taper) * (0.7 + 0.5 * random.Next()));
                    double y = crown.At - crown.Tall + 2 * crown.Tall * u;
                    masses.Add(new Mass { X = RoundedSin.Cos(angle) * reach, Y = y - 0.05 * (1 - u), Z = RoundedSin.Sin(angle) * reach, Radius = reach, Flat = 0.16, FromX = 0, FromY = y, FromZ = 0 });
                }
                return masses.ToArray();
            }
            if (kind.Tuft)
            {
                masses.Add(new Mass { X = 0, Y = crown.At, Z = 0, Radius = crown.Wide * 0.55, Flat = crown.Tall / crown.Wide, FromX = 0, FromY = 0.05, FromZ = 0 });
                return masses.ToArray();
            }
            double fork = crown.At - crown.Tall * kind.Fork;
            for (int limb = 0; limb < kind.Limbs; limb++)
            {
                double angle = limb * 2.39996 + random.Next() * 0.9;
                double up = limb < 2 ? 0.55 + 0.3 * random.Next() : random.Next() * 1.1 - 0.5;
                double outer = (0.32 + 0.4 * random.Next()) * Math.Sqrt(Math.Max(0.15, 1 - up * up * 0.9));
                double radius = (0.36 + 0.24 * random.Next()) * (limb < 2 ? 1.15 : 1);
                masses.Add(new Mass
                {
                    X = RoundedSin.Cos(angle) * outer * crown.Wide, Y = crown.At + up * crown.Tall * 0.62, Z = RoundedSin.Sin(angle) * outer * crown.Wide,
                    Radius = radius * crown.Wide, Flat = 0.8, FromX = 0, FromY = fork * (0.8 + 0.3 * random.Next()), FromZ = 0,
                });
            }
            return masses.ToArray();
        }

        /// <summary>A leaf card's place on one of a tree's masses (envCrownPoint): into <c>o</c> [x, y, z from the foot (shares of the height), nx, ny, nz, depth].</summary>
        public static void CrownPoint(TreeKind kind, EnvNoise.Generator random, Mass[] masses, double[] o)
        {
            Mass mass = masses[(int)Math.Floor(random.Next() * masses.Length)];
            if (kind.Boughs)
            {
                double t = 0.05 + 0.95 * Math.Sqrt(random.Next());
                double side = (random.Next() - 0.5) * PlantTables.BoughFan * t;
                double length = JsMath.Hypot(mass.X, mass.Z);
                if (length == 0) length = 1e-3;
                double ax = mass.X / length;
                double az = mass.Z / length;
                o[0] = (ax * t - az * side) * length;
                double below = random.Next() - 0.5;
                o[1] = mass.FromY + (mass.Y - mass.FromY) * t * t + below * mass.Radius * mass.Flat;
                o[2] = (az * t + ax * side) * length;
                double turn = ((((side * 13.7 + t * 7.1) % 1) + 1) % 1 - 0.5) * PlantTables.BoughVary;
                double bx = ax * RoundedSin.Cos(turn) - az * RoundedSin.Sin(turn);
                double bz = az * RoundedSin.Cos(turn) + ax * RoundedSin.Sin(turn);
                double lift = 0.9;
                double norm = JsMath.Hypot(1, lift);
                o[3] = bx / norm;
                o[4] = lift / norm;
                o[5] = bz / norm;
                o[6] = (0.35 + 0.65 * t) * (1 - PlantTables.BoughUnder * Math.Max(0, -below * 2));
                return;
            }
            double nx = random.Next() * 2 - 1;
            double ny = random.Next() * 2 - 1;
            double nz = random.Next() * 2 - 1;
            double len = JsMath.Hypot(nx, ny, nz);
            if (len == 0) len = 1;
            nx /= len;
            ny /= len;
            nz /= len;
            double shell = 0.55 + 0.45 * Math.Sqrt(random.Next());
            o[0] = mass.X + nx * mass.Radius * shell;
            o[1] = mass.Y + ny * mass.Radius * shell * mass.Flat;
            o[2] = mass.Z + nz * mass.Radius * shell;
            double px = o[0] / kind.CrownWide;
            double py = (o[1] - kind.CrownAt) / kind.CrownTall;
            double pz = o[2] / kind.CrownWide;
            double whole = JsMath.Hypot(px, py, pz);
            if (whole == 0) whole = 1;
            double fx = nx * 0.45 + (px / whole) * 0.55;
            double fy = ny * 0.45 + (py / whole) * 0.55;
            double fz = nz * 0.45 + (pz / whole) * 0.55;
            double facing = JsMath.Hypot(fx, fy, fz);
            if (facing == 0) facing = 1;
            o[3] = fx / facing;
            o[4] = fy / facing;
            o[5] = fz / facing;
            o[6] = Math.Min(1, 0.25 + 0.75 * whole) * (0.55 + 0.45 * shell);
            if (kind.Tuft)
            {
                double outer = JsMath.Hypot(nx * 0.5, 0.85, nz * 0.5);
                o[3] = (nx * 0.5) / outer;
                o[4] = 0.85 / outer;
                o[5] = (nz * 0.5) / outer;
                o[6] = 0.8 + 0.2 * (ny * 0.5 + 0.5);
            }
        }

        // ---- the trees

        /// <summary>The trees' bands of leaf cards and wood (envBuildTrees); <c>trees</c>' masses are set. A band with no trees in it is left out.</summary>
        public static List<TreeBand> BuildTrees(PlantPlace place, List<PlantedTree> trees)
        {
            var result = new List<TreeBand>();
            var random = new EnvNoise.Generator(place.Seed * 313 + 1);
            Band[] bandSpec = PlantTables.Bands;
            var bands = new List<PlantedTree>[bandSpec.Length];
            for (int i = 0; i < bands.Length; i++) bands[i] = new List<PlantedTree>();
            foreach (PlantedTree tree in trees)
            {
                double outer = JsMath.Hypot(tree.X, tree.Z);
                int band = -1;
                for (int i = 0; i < bandSpec.Length && band < 0; i++) if (outer <= bandSpec[i].To) band = i;
                if (band >= 0) bands[band].Add(tree);
            }
            var point = new double[7];
            for (int order = 0; order < bands.Length; order++)
            {
                List<PlantedTree> members = bands[order];
                if (members.Count == 0) continue;
                Band band = bandSpec[order];
                int total = 0;
                foreach (PlantedTree tree in members) total += CardsOf(tree, band);
                var data = new TreeBand { Order = order, Cards = total, ATree = new float[total * 4], ACard = new float[total * 4], AShell = new float[total * 4], ATint = new float[total * 4] };
                double grow = JsMath.Pow((double)bandSpec[0].Cards / band.Cards, 0.42);
                data.Grow = grow;
                var shuffled = new uint[total];
                for (int index = 0; index < total; index++) shuffled[index] = (uint)index;
                for (int index = total - 1; index > 0; index--)
                {
                    int swap = (int)Math.Floor(random.Next() * (index + 1));
                    uint held = shuffled[index];
                    shuffled[index] = shuffled[swap];
                    shuffled[swap] = held;
                }
                int written = 0;
                foreach (PlantedTree tree in members)
                {
                    TreeKind kind = PlantTables.Kinds[tree.Kind];
                    Mass[] masses = CrownMasses(kind, random, Planting.TreeCrown(tree));
                    tree.Masses = masses;
                    Rgb colour = Rgb.Hex(kind.Leaf[0]);
                    colour = colour.Lerp(Rgb.Hex(kind.Leaf[1]), random.Next());
                    colour = colour.Lerp(Rgb.Hex(kind.Leaf[2]), random.Next() * 0.5);
                    int picture = kind.Picture;
                    int filled = CardsOf(tree, band);
                    for (int card = 0; card < filled; card++)
                    {
                        CrownPoint(kind, random, masses, point);
                        int at = (int)shuffled[written] * 4;
                        written++;
                        data.ATree[at] = (float)tree.X;
                        data.ATree[at + 1] = (float)tree.Y;
                        data.ATree[at + 2] = (float)tree.Z;
                        data.ATree[at + 3] = (float)tree.Height;
                        data.ACard[at] = (float)(point[0] * tree.Height);
                        data.ACard[at + 1] = (float)(point[1] * tree.Height);
                        data.ACard[at + 2] = (float)(point[2] * tree.Height);
                        data.ACard[at + 3] = (float)(kind.Card * tree.Height * (kind.Cards != 0 ? 1 : grow) * (0.8 + random.Next() * 0.5) * (kind.Boughs && order < 2 ? PlantTables.BoughNear : 1));
                        data.AShell[at] = (float)point[3];
                        data.AShell[at + 1] = (float)point[4];
                        data.AShell[at + 2] = (float)point[5];
                        data.AShell[at + 3] = (float)(point[6] + (1 - point[6]) * (1 - 1 / grow));
                        double vary = 0.85 + random.Next() * 0.3;
                        data.ATint[at] = (float)(colour.R * vary);
                        data.ATint[at + 1] = (float)(colour.G * vary);
                        data.ATint[at + 2] = (float)(colour.B * vary);
                        bool twig = order == 0 && picture == 0 && point[6] > 0.8 && random.Next() < PlantTables.Twigs;
                        double tile = twig ? PlantTables.TwigTile : picture;
                        if (kind.Cards == 0) tile += Math.Floor(random.Next() * 2);
                        data.ATint[at + 3] = (float)(tile + 0.99 * Math.Min(1, Math.Max(0, tree.Lit)) * 0.999);
                    }
                }
                if (band.Trunk) BuildWood(members, band, data);
                result.Add(data);
            }
            return result;
        }

        private static int CardsOf(PlantedTree tree, Band band)
        {
            TreeKind kind = PlantTables.Kinds[tree.Kind];
            if (kind.Cards != 0) return Math.Max(2, (int)Math.Floor((double)kind.Cards * band.Cards / PlantTables.Bands[0].Cards + 0.5));
            return band.Cards;
        }

        // The wood of each tree: its trunk and, near enough to be seen, the limb that carries each mass of its crown.
        private static void BuildWood(List<PlantedTree> members, Band band, TreeBand data)
        {
            var bTree = new List<float>();
            var bFrom = new List<float>();
            var bTo = new List<float>();
            var bBark = new List<float>();
            foreach (PlantedTree tree in members)
            {
                TreeKind kind = PlantTables.Kinds[tree.Kind];
                double tall = tree.Height;
                double radius = kind.Trunk * tall;
                bool conifer = kind.Boughs;
                Rgb colour = Rgb.Hex(kind.Bark);
                Action<double, double, double, double, double, double, double, double> wood = (fx, fy, fz, fr, tx, ty, tz, tr) =>
                {
                    bTree.Add((float)tree.X); bTree.Add((float)tree.Y); bTree.Add((float)tree.Z); bTree.Add((float)tall);
                    bFrom.Add((float)fx); bFrom.Add((float)fy); bFrom.Add((float)fz); bFrom.Add((float)fr);
                    bTo.Add((float)tx); bTo.Add((float)ty); bTo.Add((float)tz); bTo.Add((float)tr);
                    bBark.Add((float)colour.R); bBark.Add((float)colour.G); bBark.Add((float)colour.B); bBark.Add((float)tree.Lit);
                };
                Crown own = Planting.TreeCrown(tree);
                double top;
                if (conifer) top = own.At + own.Tall * 0.96;
                else if (band.Limbs)
                {
                    top = double.NegativeInfinity;
                    foreach (Mass mass in tree.Masses) top = Math.Max(top, mass.FromY);
                }
                else top = kind.CrownAt + kind.CrownTall * 0.4;
                wood(0, -0.15, 0, radius, 0, top * tall, 0, radius * (conifer ? 0.12 : 0.6));
                if (!band.Limbs) continue;
                foreach (Mass mass in tree.Masses)
                {
                    double thick = radius * (conifer ? 0.16 : 0.5);
                    wood(mass.FromX * tall, mass.FromY * tall, mass.FromZ * tall, thick, mass.X * tall, mass.Y * tall, mass.Z * tall, thick * 0.3);
                }
            }
            data.Woods = bTree.Count / 4;
            data.BTree = bTree.ToArray();
            data.BFrom = bFrom.ToArray();
            data.BTo = bTo.ToArray();
            data.BBark = bBark.ToArray();
        }

        /// <summary>A trunk's tube (three's CylinderGeometry(1, 1, 1, sides, rings, openEnded), moved up by a half): positions xyz and the triangles as three indexes them.</summary>
        public static void TrunkTube(int sides, int rings, out float[] positions, out int[] indices)
        {
            var pos = new List<float>();
            var grid = new int[rings + 1][];
            int index = 0;
            for (int y = 0; y <= rings; y++)
            {
                double v = (double)y / rings;
                grid[y] = new int[sides + 1];
                for (int x = 0; x <= sides; x++)
                {
                    double u = (double)x / sides;
                    double theta = u * (Math.PI * 2);
                    pos.Add((float)(1 * RoundedSin.Sin(theta)));
                    float lower = (float)(-v * 1 + 0.5);
                    pos.Add((float)((double)lower + 0.5));
                    pos.Add((float)(1 * RoundedSin.Cos(theta)));
                    grid[y][x] = index++;
                }
            }
            var tri = new List<int>();
            for (int x = 0; x < sides; x++)
            {
                for (int y = 0; y < rings; y++)
                {
                    int a = grid[y][x], b = grid[y + 1][x], c = grid[y + 1][x + 1], d = grid[y][x + 1];
                    tri.Add(a); tri.Add(b); tri.Add(d);
                    tri.Add(b); tri.Add(c); tri.Add(d);
                }
            }
            positions = pos.ToArray();
            indices = tri.ToArray();
        }

        // ---- the rocks

        /// <summary>three's IcosahedronGeometry(1, detail) positions, r128 PolyhedronGeometry: three to a face, as float32.</summary>
        public static float[] Icosahedron(int detail)
        {
            double t = (1 + Math.Sqrt(5)) / 2;
            double[] v =
            {
                -1, t, 0, 1, t, 0, -1, -t, 0, 1, -t, 0,
                0, -1, t, 0, 1, t, 0, -1, -t, 0, 1, -t,
                t, 0, -1, t, 0, 1, -t, 0, -1, -t, 0, 1,
            };
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            var buffer = new List<double>();
            int cols = detail + 1;
            for (int f = 0; f < faces.Length; f += 3)
            {
                double[] a = { v[faces[f] * 3], v[faces[f] * 3 + 1], v[faces[f] * 3 + 2] };
                double[] b = { v[faces[f + 1] * 3], v[faces[f + 1] * 3 + 1], v[faces[f + 1] * 3 + 2] };
                double[] c = { v[faces[f + 2] * 3], v[faces[f + 2] * 3 + 1], v[faces[f + 2] * 3 + 2] };
                var grid = new double[cols + 1][][];
                for (int i = 0; i <= cols; i++)
                {
                    grid[i] = new double[cols - i + 1][];
                    double[] aj = Lerp(a, c, (double)i / cols);
                    double[] bj = Lerp(b, c, (double)i / cols);
                    int rows = cols - i;
                    for (int j = 0; j <= rows; j++)
                        grid[i][j] = (j == 0 && i == cols) ? aj : Lerp(aj, bj, (double)j / rows);
                }
                for (int i = 0; i < cols; i++)
                {
                    for (int j = 0; j < 2 * (cols - i) - 1; j++)
                    {
                        int k = j / 2;
                        if (j % 2 == 0)
                        {
                            Push(buffer, grid[i][k + 1]); Push(buffer, grid[i + 1][k]); Push(buffer, grid[i][k]);
                        }
                        else
                        {
                            Push(buffer, grid[i][k + 1]); Push(buffer, grid[i + 1][k + 1]); Push(buffer, grid[i + 1][k]);
                        }
                    }
                }
            }
            var result = new float[buffer.Count];
            for (int i = 0; i < buffer.Count; i += 3)
            {
                // applyRadius(1): normalize().multiplyScalar(1): divideScalar(length) is multiplyScalar(1 / length).
                double x = buffer[i], y = buffer[i + 1], z = buffer[i + 2];
                double length = Math.Sqrt(x * x + y * y + z * z);
                if (length == 0) length = 1;
                double inverse = 1 / length;
                result[i] = (float)(x * inverse * 1);
                result[i + 1] = (float)(y * inverse * 1);
                result[i + 2] = (float)(z * inverse * 1);
            }
            return result;
        }

        private static double[] Lerp(double[] from, double[] to, double alpha) =>
            new[] { from[0] + (to[0] - from[0]) * alpha, from[1] + (to[1] - from[1]) * alpha, from[2] + (to[2] - from[2]) * alpha };

        private static void Push(List<double> buffer, double[] vertex) { buffer.Add(vertex[0]); buffer.Add(vertex[1]); buffer.Add(vertex[2]); }

        /// <summary>One rock form as positions round its middle (envRockForm): the ball pushed by three waves and cut flat by planes, at each of two detail levels from the same waves and cuts.</summary>
        private static float[][] MakeRockForm(RockForm form, EnvNoise.Generator random)
        {
            var waves = new double[3][];
            for (int w = 0; w < 3; w++)
            {
                double a = random.Next() * 4 - 2, b = random.Next() * 4 - 2, c = random.Next() * 4 - 2, d = random.Next() * 6.28;
                waves[w] = new[] { a, b, c, d };
            }
            var cuts = new double[form.Cuts][];
            for (int cut = 0; cut < form.Cuts; cut++)
            {
                double x = random.Next() * 2 - 1;
                double y = random.Next() * 2 - 1;
                double z = random.Next() * 2 - 1;
                double length = JsMath.Hypot(x, y, z);
                if (length == 0) length = 1;
                cuts[cut] = new[] { x / length, y / length, z / length, form.Keep + random.Next() * 0.25 };
            }
            return new[] { Shaped(form, Icosahedron(PlantTables.RockDetail), waves, cuts), Shaped(form, Icosahedron(PlantTables.StoneDetail), waves, cuts) };
        }

        private static float[] Shaped(RockForm form, float[] at, double[][] waves, double[][] cuts)
        {
            for (int index = 0; index < at.Length; index += 3)
            {
                double x = at[index], y = at[index + 1], z = at[index + 2];
                double radius = 1;
                foreach (double[] wave in waves) radius += form.Lump * RoundedSin.Sin(x * wave[0] + y * wave[1] + z * wave[2] + wave[3]);
                x *= radius;
                y *= radius;
                z *= radius;
                foreach (double[] cut in cuts)
                {
                    double over = x * cut[0] + y * cut[1] + z * cut[2] - cut[3];
                    if (over > 0)
                    {
                        x -= cut[0] * over;
                        y -= cut[1] * over;
                        z -= cut[2] * over;
                    }
                }
                at[index] = (float)(x * form.Scale[0]);
                at[index + 1] = (float)(y * form.Scale[1]);
                at[index + 2] = (float)(z * form.Scale[2]);
            }
            return at;
        }

        /// <summary>A place's rocks as one mesh, each face flat (envBuildRocks), in the JS's axes. The normals are three's computeVertexNormals on a mesh with no index.</summary>
        public static RockMesh BuildRocks(PlantPlace place, List<PlantedRock> rocks, HeightField height)
        {
            var random = new EnvNoise.Generator(place.Seed * 811 + 5);
            RockForm[] forms = PlantTables.RockForms;
            // made[form][0]: detail, made[form][1]: the stones' coarser ball
            var made = new float[forms.Length][][];
            for (int i = 0; i < forms.Length; i++) made[i] = MakeRockForm(forms[i], random);
            int total = 0;
            foreach (PlantedRock rock in rocks) total += Of(made, rock).Length;
            var mesh = new RockMesh { Vertices = total / 3, Position = new float[total], ARock = new float[total / 3 * 4], AUp = new float[total / 3], Normal = new float[total] };
            Rgb colour = Rgb.Hex(PlantTables.RockColour);
            int written = 0;
            foreach (PlantedRock rock in rocks)
            {
                float[] form = Of(made, rock);
                double tall = forms[rock.Form].Scale[1] * rock.Size;
                double cos = RoundedSin.Cos(rock.Turn);
                double sin = RoundedSin.Sin(rock.Turn);
                double tone = 0.82 + random.Next() * 0.36;
                for (int index = 0; index < form.Length; index += 3)
                {
                    double x = rock.X + (form[index] * cos - form[index + 2] * sin) * rock.Size;
                    double z = rock.Z + (form[index] * sin + form[index + 2] * cos) * rock.Size;
                    double y = rock.Y + tall * (1 - 2 * PlantTables.RockSink) + form[index + 1] * rock.Size;
                    mesh.Position[written] = (float)x;
                    mesh.Position[written + 1] = (float)y;
                    mesh.Position[written + 2] = (float)z;
                    int vertex = written / 3;
                    mesh.ARock[vertex * 4] = (float)(colour.R * tone);
                    mesh.ARock[vertex * 4 + 1] = (float)(colour.G * tone);
                    mesh.ARock[vertex * 4 + 2] = (float)(colour.B * tone);
                    mesh.ARock[vertex * 4 + 3] = (float)Math.Min(1, Math.Max(0, rock.Lit));
                    mesh.AUp[vertex] = (float)Math.Min(1, Math.Max(0, (y - height.At(x, z)) / Math.Max(0.1, tall * 2 * (1 - PlantTables.RockSink))));
                    written += 3;
                }
            }
            FlatNormals(mesh.Position, mesh.Normal);
            return mesh;
        }

        private static float[] Of(float[][][] made, PlantedRock rock) => made[rock.Form][rock.Size < PlantTables.StoneBelow ? 1 : 0];

        /// <summary>three's computeVertexNormals for a geometry with no index (cb = (pC - pB) x (pA - pB), the same for the face's three corners), then normalizeNormals.</summary>
        public static void FlatNormals(float[] position, float[] normal)
        {
            for (int i = 0; i < position.Length; i += 9)
            {
                double ax = position[i], ay = position[i + 1], az = position[i + 2];
                double bx = position[i + 3], by = position[i + 4], bz = position[i + 5];
                double cx = position[i + 6], cy = position[i + 7], cz = position[i + 8];
                double cbx = cx - bx, cby = cy - by, cbz = cz - bz;
                double abx = ax - bx, aby = ay - by, abz = az - bz;
                float nx = (float)(cby * abz - cbz * aby), ny = (float)(cbz * abx - cbx * abz), nz = (float)(cbx * aby - cby * abx);
                for (int k = 0; k < 3; k++)
                {
                    normal[i + k * 3] = nx;
                    normal[i + k * 3 + 1] = ny;
                    normal[i + k * 3 + 2] = nz;
                }
            }
            for (int i = 0; i < normal.Length; i += 3)
            {
                double x = normal[i], y = normal[i + 1], z = normal[i + 2];
                double length = Math.Sqrt(x * x + y * y + z * z);
                if (length == 0) length = 1;
                double inverse = 1 / length;
                normal[i] = (float)(x * inverse);
                normal[i + 1] = (float)(y * inverse);
                normal[i + 2] = (float)(z * inverse);
            }
        }

        // ---- the grass

        /// <summary>One blade: <c>segments</c> quads tapering to a point (grass.js envBladeGeometry): aBlade (side -1, 1, 0 at the tip; how far up) per vertex, and the triangles.</summary>
        public static void BladeGeometry(int segments, out float[] blade, out int[] index)
        {
            var b = new List<float>();
            var ix = new List<int>();
            for (int row = 0; row < segments; row++)
            {
                float up = (float)((double)row / segments);
                b.Add(-1); b.Add(up); b.Add(1); b.Add(up);
            }
            b.Add(0); b.Add(1);
            for (int row = 0; row < segments - 1; row++)
            {
                int a = row * 2;
                ix.Add(a); ix.Add(a + 1); ix.Add(a + 2); ix.Add(a + 1); ix.Add(a + 3); ix.Add(a + 2);
            }
            int last = (segments - 1) * 2;
            ix.Add(last); ix.Add(last + 1); ix.Add(last + 2);
            blade = b.ToArray();
            index = ix.ToArray();
        }

        /// <summary>The grass rings of a place (envBuildGrass's roots): one stream from the place's seed through the rings, each ring then laid down cell by cell (envGrassCells).</summary>
        public static GrassRing[] BuildGrass(PlantPlace place)
        {
            var random = new EnvNoise.Generator(place.Seed * 131 + 7);
            GrassLayer[] layers = PlantTables.GrassLayers;
            var rings = new GrassRing[layers.Length];
            for (int order = 0; order < layers.Length; order++)
            {
                GrassLayer layer = layers[order];
                var roots = new float[layer.Count * 4];
                for (int at = 0; at < roots.Length; at += 4)
                {
                    roots[at] = (float)(random.Next() * layer.Tile);
                    roots[at + 1] = (float)(random.Next() * layer.Tile);
                    roots[at + 2] = (float)random.Next();
                    roots[at + 3] = (float)random.Next();
                }
                GrassCells(roots, layer.Tile);
                rings[order] = new GrassRing { Count = layer.Count, Roots = roots };
            }
            return rings;
        }

        /// <summary>
        /// Order a ring's roots so that blades drawn together stand together (envGrassCells): in GrassRuns runs, each the whole tile at an even
        /// sprinkle, and within a run by the cell of a GrassCells-square grid the blade falls in, the cells taken in rows. A stable order (ties by index).
        /// </summary>
        public static void GrassCells(float[] roots, double tile)
        {
            int cells = PlantTables.GrassCells, runs = PlantTables.GrassRuns;
            int count = roots.Length / 4;
            var keys = new long[count];
            for (int at = 0; at < count; at++)
            {
                int cell = Math.Min(cells - 1, (int)Math.Floor((roots[at * 4 + 1] / tile) * cells)) * cells + Math.Min(cells - 1, (int)Math.Floor((roots[at * 4] / tile) * cells));
                int key = (int)Math.Floor(((double)at / count) * runs) * cells * cells + cell;
                keys[at] = ((long)key << 32) | (uint)at;
            }
            Array.Sort(keys);
            var copy = (float[])roots.Clone();
            for (int to = 0; to < count; to++)
            {
                int from = (int)(keys[to] & 0xffffffffL);
                Array.Copy(copy, from * 4, roots, to * 4, 4);
            }
        }
    }
}
