using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using NUnit.Framework;
using Ditch = Hacs.Sim.Engine.Ditch;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>
    /// Pyongyang drawn from the sim's solids (KoreaTown), checked on the drawn vertices themselves, which are pure: every solid a man can meet is covered by a drawn piece, what he
    /// can stand on is drawn at the height he stands at, nothing is drawn standing on the fought floor where the sim has nothing, and every building reaches the ground.
    /// </summary>
    public sealed class KoreaTownTests
    {
        private static readonly string[] Keys = { "pyongyangtown", "pyongyang" };

        /// <summary>The highest drawn point over (x, z), and the lowest, of some triangles laid on a grid of 0.1 m.</summary>
        private sealed class Sheet
        {
            private const double Cell = 0.1;
            private readonly Dictionary<long, double> _top = new Dictionary<long, double>();
            public double Low = double.MaxValue;

            public Sheet(IEnumerable<TownMesh> meshes)
            {
                foreach (TownMesh mesh in meshes)
                    foreach (TownMesh.Part p in mesh.Parts.Values)
                        for (int i = 0; i < p.Indices.Count; i += 3) Add(p.Positions[p.Indices[i]], p.Positions[p.Indices[i + 1]], p.Positions[p.Indices[i + 2]]);
            }

            private static long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

            private void Add(P3 a, P3 b, P3 c)
            {
                Low = Math.Min(Low, Math.Min(a.Y, Math.Min(b.Y, c.Y)));
                double area = (b.X - a.X) * (c.Z - a.Z) - (c.X - a.X) * (b.Z - a.Z);
                if (Math.Abs(area) < 1e-9) return;
                int i0 = (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X)) / Cell), i1 = (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X)) / Cell);
                int j0 = (int)Math.Floor(Math.Min(a.Z, Math.Min(b.Z, c.Z)) / Cell), j1 = (int)Math.Ceiling(Math.Max(a.Z, Math.Max(b.Z, c.Z)) / Cell);
                for (int i = i0; i <= i1; i++)
                    for (int j = j0; j <= j1; j++)
                    {
                        double x = i * Cell, z = j * Cell;
                        double u = ((x - a.X) * (c.Z - a.Z) - (c.X - a.X) * (z - a.Z)) / area, v = ((b.X - a.X) * (z - a.Z) - (x - a.X) * (b.Z - a.Z)) / area;
                        if (u < -1e-9 || v < -1e-9 || u + v > 1 + 1e-9) continue;
                        double y = a.Y + u * (b.Y - a.Y) + v * (c.Y - a.Y);
                        long key = Key(i, j);
                        if (!_top.TryGetValue(key, out double had) || y > had) _top[key] = y;
                    }
            }

            /// <summary>The highest drawn point within a cell of (x, z); NaN where nothing is drawn.</summary>
            public double Top(double x, double z)
            {
                int i = (int)Math.Round(x / Cell), j = (int)Math.Round(z / Cell);
                double top = double.NaN;
                for (int a = -1; a <= 1; a++)
                    for (int b = -1; b <= 1; b++)
                        if (_top.TryGetValue(Key(i + a, j + b), out double y) && !(y <= top)) top = y;
                return top;
            }
        }

        /// <summary>Points over a solid's footprint in Unity's frame, with its share along its own u axis (0..1).</summary>
        private static IEnumerable<(double X, double Z, double U)> Footprint(KoreaTown town, TownSolid s)
        {
            double yaw = s.Yaw ?? 0, c = Math.Cos(yaw), n = Math.Sin(yaw);
            int nu = Math.Max(4, (int)Math.Min(24, s.Size[0] / 0.5)), nv = Math.Max(4, (int)Math.Min(12, s.Size[1] / 0.5));
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    double t = (i + 0.5) / nu, u = (t - 0.5) * s.Size[0], v = ((j + 0.5) / nv - 0.5) * s.Size[1];
                    double x = s.At[0] + c * u + n * v, z = s.At[1] - n * u + c * v;
                    yield return (x - town.Shift, -z, t);
                }
        }

        private static TownMesh[] Drawn(KoreaTown town, KoreaTown.Item item) => town.Build(new KoreaTown.Settings { Middle = 1000 }, item).Select(b => b.Mesh).ToArray();

        [Test]
        public void EverySolidIsNamedOnce()
        {
            KoreaTown town = KoreaTown.For("pyongyangtown");
            int next = 0;
            foreach (KoreaTown.Item item in town.Items.Where(i => i.First >= 0))
            {
                Assert.That(item.First, Is.EqualTo(next), item.Kind);
                next += item.Count;
            }
            Assert.That(next, Is.EqualTo(town.Solids.Count));
            Assert.That(town.Solids.Count, Is.EqualTo(931));
            foreach (KoreaTown.Item item in town.Items.Where(i => i.Kind == "field")) Assert.That(town.Solids[item.First].Kind, Is.EqualTo("field"));
            Assert.That(town.Solids.Count(s => s.Kind == "field"), Is.EqualTo(3));
        }

        [TestCaseSource(nameof(Keys))]
        public void EverySolidIsCoveredByADrawnPiece(string key)
        {
            KoreaTown town = KoreaTown.For(key);
            List<KoreaTown.Planted> trees = town.Trees();
            var bare = new List<string>();
            int covered = 0;
            foreach (KoreaTown.Item item in town.Items.Where(i => i.First >= 0 && !KoreaTown.Unseen(i.Kind)))
            {
                TownSolid first = town.Solids[item.First];
                if (trees.Any(t => Math.Abs(t.X - (first.At[0] - town.Shift)) < 1e-6 && Math.Abs(t.Z + first.At[1]) < 1e-6)) { covered += item.Count; continue; }
                var sheet = new Sheet(Drawn(town, item));
                for (int k = 0; k < item.Count; k++)
                {
                    TownSolid s = town.Solids[item.First + k];
                    int all = 0, over = 0;
                    foreach ((double x, double z, double _) in Footprint(town, s))
                    {
                        all++;
                        double top = sheet.Top(x, z), ground = town.Ground.At(x, z);
                        // (a wall stands over the ground at least knee high; a floor is drawn, wherever it lies)
                        if (s.Kind == "wall" ? top > Math.Max(ground, s.Bottom.Value) + 0.4 : !double.IsNaN(top)) over++;
                    }
                    if (over < all * (s.Kind == "wall" ? 0.5 : 0.85)) bare.Add(item.Kind + " " + (item.First + k) + " (" + over + "/" + all + ")");
                    else covered++;
                }
            }
            Assert.That(bare, Is.Empty, "solids with nothing drawn over them: " + string.Join(", ", bare.Take(20)));
            Assert.That(covered, Is.EqualTo(931 - 3 - town.Items.Where(i => i.Kind == "bound").Sum(i => i.Count)));
        }

        [Test]
        public void WhatAManStandsOnIsDrawnWhereHeStands()
        {
            KoreaTown town = KoreaTown.For("pyongyang");
            int floors = 0;
            foreach (KoreaTown.Item item in town.Items.Where(i => i.First >= 0))
                for (int k = 0; k < item.Count; k++)
                {
                    TownSolid s = town.Solids[item.First + k];
                    if (s.Kind != "slab" && s.Kind != "ramp" && s.Kind != "stairs") continue;
                    var sheet = new Sheet(Drawn(town, item));
                    int all = 0, right = 0;
                    foreach ((double x, double z, double t) in Footprint(town, s))
                    {
                        double y = s.Kind == "slab" ? s.Top.Value : s.Kind == "ramp" ? s.From.Value + t * (s.To.Value - s.From.Value) : s.From.Value + Math.Ceiling(t * s.Steps.Value) * s.Rise.Value;
                        all++;
                        double top = sheet.Top(x, z);
                        // (a step's riser is within a tread of it; what stands on a floor, a house or a parapet, is over it)
                        if (top > y - 0.2) right++;
                    }
                    floors++;
                    Assert.That(right, Is.GreaterThan(all * 0.85), item.Kind + " " + (item.First + k) + ": drawn under the floor the sim has");
                }
            Assert.That(floors, Is.GreaterThan(200));
        }

        [TestCase("pyongyangtown", 14, 9)]
        [TestCase("pyongyang", 70, 9)]
        public void NothingStandsOnTheFoughtFloorWhereTheSimHasNothing(string key, double hx, double hz)
        {
            KoreaTown town = KoreaTown.For(key);
            TownSolid[] solids = town.Items.Where(i => i.First >= 0 && !KoreaTown.Unseen(i.Kind)).SelectMany(i => Enumerable.Range(i.First, i.Count)).Select(i => town.Solids[i]).ToArray();
            bool InSolid(P3 p)
            {
                double px = p.X + town.Shift, pz = -p.Z;
                foreach (TownSolid s in solids)
                {
                    double dx = px - s.At[0], dz = pz - s.At[1], yaw = s.Yaw ?? 0, u = dx * Math.Cos(yaw) - dz * Math.Sin(yaw), v = dx * Math.Sin(yaw) + dz * Math.Cos(yaw);
                    if (Math.Abs(u) < s.Size[0] / 2 + 0.3 && Math.Abs(v) < s.Size[1] / 2 + 0.3) return true;
                }
                return false;
            }
            var wrong = new List<string>();
            foreach (KoreaTown.Block block in town.Build())
                foreach (KeyValuePair<string, TownMesh.Part> part in block.Mesh.Parts)
                {
                    TownMesh.Part m = part.Value;
                    for (int i = 0; i < m.Indices.Count; i += 3)
                    {
                        P3 a = m.Positions[m.Indices[i]], b = m.Positions[m.Indices[i + 1]], c = m.Positions[m.Indices[i + 2]];
                        if (Math.Min(a.X, Math.Min(b.X, c.X)) > hx || Math.Max(a.X, Math.Max(b.X, c.X)) < -hx || Math.Min(a.Z, Math.Min(b.Z, c.Z)) > hz || Math.Max(a.Z, Math.Max(b.Z, c.Z)) < -hz) continue;
                        for (int u = 0; u <= 4; u++)
                            for (int v = 0; u + v <= 4; v++)
                            {
                                P3 p = a * ((4 - u - v) / 4.0) + b * (u / 4.0) + c * (v / 4.0);
                                if (Math.Abs(p.X) > hx || Math.Abs(p.Z) > hz) continue;
                                double up = p.Y - town.Ground.At(p.X, p.Z);
                                if (up < 0.15 || up > 2.3 || InSolid(p)) continue;   // (over 2.3 m: the eaves of the houses along the street)
                                wrong.Add(part.Key + " at " + p.X.ToString("0.0") + ", " + p.Z.ToString("0.0") + ", " + up.ToString("0.00") + " m up");
                            }
                    }
                }
            Assert.That(wrong, Is.Empty, string.Join("; ", wrong.Take(10)));
        }

        [Test]
        public void EveryBuildingReachesTheGround()
        {
            KoreaTown town = KoreaTown.For("pyongyangtown");
            foreach (KoreaTown.Item item in town.Items)
            {
                if (KoreaTown.Unseen(item.Kind) || item.Kind == "gatestair" || item.Kind == "terraceend" || item.Kind == "way" || item.Kind == "street" || item.Kind == "flags" || item.Kind == "bell" || item.Kind == "passage") continue;
                if (item.Kind == "pavilion" && item.N[1] == 0) continue;   // (it stands on its gate's block)
                TownMesh[] meshes = Drawn(town, item);
                if (meshes.Length == 0) continue;   // (the landscape's own tree)
                double low = double.MaxValue, ground = double.MaxValue;
                foreach (TownMesh m in meshes)
                    foreach (TownMesh.Part p in m.Parts.Values)
                        foreach (P3 v in p.Positions) { low = Math.Min(low, v.Y); }
                if (item.First >= 0)
                {
                    TownSolid s = town.Solids[item.First];
                    foreach ((double x, double z, double _) in Footprint(town, s)) ground = Math.Min(ground, town.Ground.At(x, z));
                }
                else
                {
                    P3 at = meshes[0].Parts.Values.First().Positions[0];
                    ground = town.Ground.At(at.X, at.Z) + 0.6;
                }
                // (the pagoda, the lanterns and the bell's house stand on the temple's terraces, a tor's upper block on its heart)
                if (item.First >= 0)
                {
                    TownSolid s = town.Solids[item.First];
                    foreach (TownSolid floor in town.Solids.Where((f, k) => f.Kind == "slab" && (k < item.First || k >= item.First + item.Count)))
                        if (Math.Abs(floor.At[0] - s.At[0]) < floor.Size[0] / 2 && Math.Abs(floor.At[1] - s.At[1]) < floor.Size[1] / 2 && floor.Top.Value < s.Bottom.Value + 2.5) ground = Math.Max(ground, floor.Top.Value);
                    if (item.Kind == "rock" && item.N[0] > ground + 0.5) ground = item.N[0];
                }
                Assert.That(low, Is.LessThan(ground + 0.02), item.Kind + " " + item.First + " floats");
            }
        }

        [Test]
        public void TheGroundIsTheSimsFieldsAndTheWebsFarCountryMeetsThem()
        {
            KoreaTown town = KoreaTown.For("pyongyang");
            TownSolid[] fields = town.Solids.Where(s => s.Kind == "field").ToArray();
            for (int f = 0; f < 3; f++)
            {
                TownSolid s = fields[f];
                int nu = (int)s.Cells[0], nv = (int)s.Cells[1];
                for (int j = 0; j <= nv; j++)
                    for (int i = 0; i <= nu; i++)
                    {
                        double x = s.At[0] + s.Size[0] * (i / (double)nu - 0.5), z = s.At[1] + s.Size[1] * (j / (double)nv - 0.5), h = s.Heights[j * (nu + 1) + i];
                        // (the ported makers of the field before the wall and of the river's bank give the sim's samples back; the town's are read)
                        if (f == 0) Assert.That(KoreaGround.Outside(x, z), Is.EqualTo(h).Within(1e-9), "outside " + x + ", " + z);
                        if (f == 2) Assert.That(KoreaGround.Far(x, z), Is.EqualTo(h).Within(1e-9), "south " + x + ", " + z);
                        double in_ = 1e-7, xi = Math.Max(s.At[0] - s.Size[0] / 2 + in_, Math.Min(s.At[0] + s.Size[0] / 2 - in_, x)), zi = Math.Max(s.At[1] - s.Size[1] / 2 + in_, Math.Min(s.At[1] + s.Size[1] / 2 - in_, z));
                        Assert.That(town.Ground.InPlace(xi, zi), Is.EqualTo(h).Within(1e-4), "field " + f + " at " + x + ", " + z);
                    }
            }
            // (over the walked place's edges the ground runs on without a step)
            // (at the fields' own samples; between them the sim's cells are flat over 5 m and the maker is not)
            for (double t = -125; t <= 125; t += 5)
            {
                Assert.That(town.Ground.InPlace(-149.001, t), Is.EqualTo(town.Ground.InPlace(-148.999, t)).Within(0.01), "west edge " + t);
                Assert.That(town.Ground.InPlace(148.801, t), Is.EqualTo(town.Ground.InPlace(148.799, t)).Within(0.01), "east edge " + t);
            }
        }

        [Test]
        public void TheWallsGroundIsTheCustomBattlesOwn()
        {
            // (the walls' stage: the custom battle's ground is the field before the wall, and its wall a rampart's profile (StoryWalls.WallWorks): the drawn face, walk and bank are there)
            KoreaTown town = KoreaTown.For("pyongyang");
            var sim = new PyongyangTown(PyongyangTables.Load());
            Func<double, double, double> field = PlaceFloorLock.SimGround(new[] { sim.Outside() });
            for (double x = -72; x <= 1; x += 1)
                for (double z = -11; z <= 11; z += 1) Assert.That(town.Ground.At(x, -z), Is.EqualTo(field(x, z)), "the fought field at " + x + ", " + z);
            Ditch wall = StoryWalls.WallWorks(KoreaGround.WallX, new[] { -9.5, 9.5 }, KoreaGround.WallHigh).Works.Ditches[0];
            double Profile(double d)
            {
                for (int k = 0; k + 1 < wall.Profile.Count; k++)
                {
                    double[] a = wall.Profile[k], b = wall.Profile[k + 1];
                    if (d <= b[0]) return a[1] + (b[1] - a[1]) * (d - a[0]) / (b[0] - a[0]);
                }
                return 0;
            }
            var sheet = new Sheet(town.Items.Where(i => i.Kind == "rampart").SelectMany(i => Drawn(town, i)));
            for (double z = -8.5; z <= 8.5; z += 0.5)
            {
                for (double x = 2.4; x < 4.7; x += 0.4) Assert.That(sheet.Top(x, z), Is.EqualTo(Profile(x - 1)).Within(0.1), "the walk at " + x + ", " + z);
                for (double x = 5; x < 70; x += 1) Assert.That(town.Ground.At(x, z), Is.EqualTo(Profile(x - 1)).Within(1e-6), "the bank and the street behind it at " + x + ", " + z);
            }
        }

        [TestCase("pyongyangtown", 14, 9)]
        [TestCase("pyongyang", 70, 9)]
        public void TheStagesTerrainOverTheFloorIsTheSims(string key, double hx, double hz)
        {
            KoreaTown town = KoreaTown.For(key);
            PlaceRelief.Recipe flat = PlaceRelief.For(PlaceFamilies.Snow);
            flat.Amplitude = 0; flat.Erosion = 0;
            PlaceLandscape.Plan plan = PlaceLandscape.Make(key, PlaceFamilies.Snow, hx, hz, town.Ground.At, PlaceLandscape.Piece.All, true);
            plan.Held = (x, z) => town.Held(x, z);
            double[] h = PlaceRelief.Heights(plan.Shaped, hx, hz, 2, flat);
            PlaceRelief.Grid grid = PlaceRelief.NearFor(hx, hz, 2);
            plan.Apply(h, grid);
            for (int j = 1; j < grid.Samples - 1; j++)
                for (int i = 1; i < grid.Samples - 1; i++)
                {
                    double x = grid.X(i), z = grid.X(j), px = x + town.Shift;
                    if (Math.Abs(z) < 129 && px > -148 && px < 250) Assert.That(h[j * grid.Samples + i], Is.EqualTo(town.Ground.At(x, z)).Within(1e-9), "the town's ground at " + x + ", " + z);
                }
            Assert.That(plan.Rivers, Is.Empty);
            Assert.That(plan.Sites, Is.Empty);
        }

        [TestCaseSource(nameof(Keys))]
        public void TheLandscapesTreesAndRocksKeepOutOfTheTownAndItsRiver(string key)
        {
            KoreaTown town = KoreaTown.For(key);
            PlaceLandscape.Plan plan = PlaceLandscape.Make(key, PlaceFamilies.Snow, 14, 9, town.Ground.At, PlaceLandscape.Piece.All, true);
            plan.Held = (x, z) => town.Held(x, z);
            List<PlaceScatter.Thing> things = PlaceScatter.Plan(plan, town.Ground.At, new PlaceScatter.Rules { MaxTrees = 6000 });
            Assert.That(things.Count, Is.GreaterThan(200), "woods on the hills");
            foreach (PlaceScatter.Thing t in things)
            {
                double px = t.X + town.Shift, pz = -t.Z;
                Assert.That(px > -150 && px < 312 && Math.Abs(pz) < 130, Is.False, t.Kind + " in the town at " + px + ", " + pz);
                Assert.That(pz > 150 && pz < 600, Is.False, t.Kind + " on the river at " + px + ", " + pz);
            }
            Assert.That(town.Trees().Count, Is.GreaterThan(60), "the field's own trees are stood with them");
        }

        [Test]
        public void MountainsStandBehindTheTownAndNoneOnTheRiverOrTheTown()
        {
            KoreaTown town = KoreaTown.For("pyongyangtown");
            double Rise(double bearing)
            {
                double most = 0;
                for (double r = 200; r < 5000; r += 40) most = Math.Max(most, Math.Atan2(town.Ground.At(r * Math.Sin(bearing), r * Math.Cos(bearing)) - 2, r) * 180 / Math.PI);
                return most;
            }
            for (double b = -0.9; b <= 0.9; b += 0.15) Assert.That(Rise(b), Is.InRange(4, 42), "the skyline to the north, " + b);   // (final: crags to 440 m, from 28 degrees at most)
            for (double x = -140; x < 140; x += 10) Assert.That(KoreaGround.Mountains(x, 0), Is.EqualTo(0));
            Assert.That(KoreaGround.Far(400, 350), Is.EqualTo(KoreaGround.IceLevel).Within(1e-9));
        }

        [TestCase("pyongyangtown", 1150000, 720)]
        [TestCase("pyongyang", 900000, 680)]
        public void TheTownIsMergedByBlockAndSurface(string key, int vertices, int renderers)
        {
            KoreaTown town = KoreaTown.For(key);
            List<KoreaTown.Block> blocks = town.Build();
            int v = blocks.Sum(b => b.Mesh.Vertices), r = blocks.Sum(b => b.Mesh.Parts.Count);
            TestContext.WriteLine(key + ": " + blocks.Count + " blocks, " + r + " renderers (" + blocks.Where(b => b.Cast).Sum(b => b.Mesh.Parts.Count(p => p.Key != "snowroof" && p.Key != "hanji" && p.Key != "dark" && p.Key != "shoji"))
                + " throwing shadows), " + v + " vertices, " + blocks.Sum(b => b.Mesh.Triangles) + " triangles");
            Assert.That(v, Is.LessThan(vertices));
            Assert.That(r, Is.LessThan(renderers));
            Assert.That(blocks.Count, Is.LessThan(110), "blocks, not houses");
            Assert.That(blocks.Any(b => !b.Low), "the streets round the fight can be cleared for the view");
        }

        /// <summary>
        /// Pyongyang to the vertex, so that moving its code cannot move the town. The totals are those measured at 88e6b954f. TownPrint.txt holds more, a hash of every block's every
        /// surface (positions, normals, uv, shade and indices): HACS_WRITE_PRINT=1 writes it, to be done on the commit before a move and compared on the one after.
        /// </summary>
        [TestCase("pyongyangtown", 80, 671, 1139048, 803968)]   // (final: the siege's banners and braziers, the walls' cold rubble)
        [TestCase("pyongyang", 79, 631, 870810, 543056)]
        public void TheTownIsTheSameToTheVertex(string key, int blocks, int renderers, int vertices, int triangles)
        {
            List<KoreaTown.Block> built = KoreaTown.For(key).Build();
            var print = new List<string>();
            foreach (KoreaTown.Block b in built.OrderBy(b => b.Name, StringComparer.Ordinal))
                foreach (KeyValuePair<string, TownMesh.Part> part in b.Mesh.Parts.OrderBy(q => q.Key, StringComparer.Ordinal))
                {
                    ulong h = 14695981039346656037UL;
                    void Mix(long v) { unchecked { for (int i = 0; i < 8; i++) { h ^= (byte)(v >> (8 * i)); h *= 1099511628211UL; } } }
                    void Real(double v) => Mix(BitConverter.DoubleToInt64Bits(v));
                    TownMesh.Part m = part.Value;
                    for (int i = 0; i < m.Positions.Count; i++)
                    {
                        P3 a = m.Positions[i], n = m.Normals[i];
                        Real(a.X); Real(a.Y); Real(a.Z); Real(n.X); Real(n.Y); Real(n.Z); Real(m.U[i]); Real(m.V[i]); Real(m.Shade[i]);
                    }
                    foreach (int i in m.Indices) Mix(i);
                    print.Add(key + "|" + b.Name + "|" + (b.Low ? "low" : "near") + (b.Cast ? "+cast" : "") + "|" + part.Key + "|" + m.Positions.Count + "|" + h.ToString("x16"));
                }
            string file = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Here()), "TownPrint-" + key + ".txt");
            if (Environment.GetEnvironmentVariable("HACS_WRITE_PRINT") == "1") System.IO.File.WriteAllText(file, string.Join("\n", print) + "\n");
            Assert.That((built.Count, built.Sum(b => b.Mesh.Parts.Count), built.Sum(b => b.Mesh.Vertices), built.Sum(b => b.Mesh.Triangles)), Is.EqualTo((blocks, renderers, vertices, triangles)));
            if (System.IO.File.Exists(file)) Assert.That(print, Is.EqualTo(System.IO.File.ReadAllText(file).Replace("\r\n", "\n").TrimEnd('\n').Split('\n')));
            else TestContext.WriteLine("no " + file + ": only the totals were compared");
        }

        private static string Here([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;

        [Test]
        public void TheSnowIsASettingAndTheTownStandsBare()
        {
            KoreaTown town = KoreaTown.For("pyongyang");
            int White(double snow) => town.Build(new KoreaTown.Settings { Snow = snow }).Sum(b => b.Mesh.Parts.TryGetValue("snowroof", out TownMesh.Part p) ? p.Indices.Count / 3 : 0);
            Assert.That(White(0), Is.EqualTo(0));
            Assert.That(White(0.2), Is.GreaterThan(0).And.LessThan(White(0.45)));
            Assert.That(White(0.45), Is.LessThan(White(0.9)));
        }

        [Test]
        public void TheLitWindowsAreASettingAndThePlanStandsAsItDid()
        {
            KoreaTown town = KoreaTown.For("pyongyangtown");
            List<KoreaTown.Block> day = town.Build(new KoreaTown.Settings { Lit = 0, Lanterns = false }), night = town.Build(new KoreaTown.Settings { Lit = 0.7 });
            Assert.That(day.Any(b => b.Mesh.Parts.ContainsKey("shoji")), Is.False);
            Assert.That(night.Count(b => b.Mesh.Parts.ContainsKey("shoji")), Is.GreaterThan(10));
            Assert.That(night.Sum(b => b.Mesh.Vertices), Is.EqualTo(day.Sum(b => b.Mesh.Vertices)), "a window lit is the same window");
        }

        [Test]
        public void TheKitTakesAnySizeAndStyle()
        {
            foreach (TownStyle style in new[] { TownStyle.House(), TownStyle.Palace(), TownStyle.Ming() })
                foreach (int detail in new[] { 0, 1, 2 })
                    foreach (double[] size in new[] { new double[] { 4, 4 }, new double[] { 5, 12 }, new double[] { 18, 8 } })
                    {
                        var m = new TownMesh();
                        double top = GiwaKit.Roof(m, new TownFrame(new P3(3, 1, -2), 35), size[0], size[1], 3, style, detail);
                        Assert.That(top, Is.InRange(3.5, 12));
                        double reach = Math.Sqrt(size[0] * size[0] + size[1] * size[1]) / 2 + 1.5 * (style.Overhang + style.Flare) + 0.3;
                        foreach (TownMesh.Part p in m.Parts.Values)
                            for (int i = 0; i < p.Positions.Count; i++)
                            {
                                P3 v = p.Positions[i];
                                Assert.That(Math.Sqrt((v.X - 3) * (v.X - 3) + (v.Z + 2) * (v.Z + 2)), Is.LessThan(reach));
                                Assert.That(v.Y, Is.InRange(2.0, 1 + top + 3));
                                Assert.That(p.Normals[i].Length, Is.EqualTo(1).Within(1e-6));
                            }
                    }
        }
    }
}
