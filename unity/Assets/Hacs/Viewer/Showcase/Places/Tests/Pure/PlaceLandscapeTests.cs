using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Viewer.Land;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // The landscape layer round a battlefield (owner 12-21: hills, slopes, rivers, trees, rocks, buildings): its relief blends from the locked floor, its water and pads
    // never touch the floor or its margin (the floor lock's SameFloor still holds with every piece on), its scatter keeps off the floor, the water and the pads, and the
    // web's own Canton buildings and paddies stand where the web has them.
    public sealed class PlaceLandscapeTests
    {
        [TearDown]
        public void Off() => PlaceLandscape.Reset();

        // (the sim's ground in its own frame: a gentle uneven lie over the floor, as a .hland's)
        private static double Sim(double x, double z) => 0.4 * Math.Sin(x * 0.11) + 0.25 * Math.Cos(z * 0.07) + 0.01 * x - 0.02 * z;

        // (the stage's ground in Unity's frame: the sim's (x, -z), as LandView's height field is over the floor)
        private static double Ground(double x, double z) => Sim(x, -z);

        private static PlaceLandscape.Plan Make(string key, string family, double hx = 22, double hz = 11, PlaceLandscape.Piece pieces = PlaceLandscape.Piece.All) =>
            PlaceLandscape.Make(key, family, hx, hz, Ground, pieces);

        [Test]
        public void ThePagesLandIsAddedOnceNotOverTheSourcesOwnGround()
        {
            // (next19: on a ground that is already the source's land (PlaceStage's LandView), the plan adds only the family's hills; on a level ground it adds the page's
            // land itself. Twice, the plain's 400 m far ridges stood 800 m, a pale wall at 9 degrees where the page's horizon is at 4.4)
            var mine = PlaceLandscape.Make("plain", PlaceFamilies.Field, 22, 11, Ground, PlaceLandscape.Piece.Relief, groundHasWeb: true);
            var level = PlaceLandscape.Make("plain", PlaceFamilies.Field, 22, 11, Ground, PlaceLandscape.Piece.Relief);
            Assert.That(mine.Recipe.Web, Is.Not.Null, "the plain has the page's land");
            double hillsAtMost = mine.Recipe.Hills * mine.Recipe.Grow * 1.6, mineMost = 0, levelMost = 0;
            for (double r = 2000; r <= 8000; r += 250)
                for (int k = 0; k < 24; k++)
                {
                    double a = k * Math.PI / 12, x = r * Math.Cos(a), z = r * Math.Sin(a);
                    mineMost = Math.Max(mineMost, Math.Abs(mine.Extra(x, z)));
                    levelMost = Math.Max(levelMost, Math.Abs(level.Extra(x, z)));
                }
            Assert.That(mineMost, Is.LessThanOrEqualTo(hillsAtMost), "over the source's own land only the family's hills");
            Assert.That(levelMost, Is.GreaterThan(150), "over a level ground the page's far ridges");
        }

        [Test]
        public void TheSwitchesArePerPlaceAndOffByDefault()
        {
            Assert.That(PlaceLandscape.For("meadow"), Is.EqualTo(PlaceLandscape.Piece.None));
            PlaceLandscape.Parse("meadow:relief+water, pearlRiver, *:rocks, field:nonsense");
            Assert.That(PlaceLandscape.On("meadow", PlaceLandscape.Piece.Relief), Is.True);
            Assert.That(PlaceLandscape.On("meadow", PlaceLandscape.Piece.Trees), Is.False);
            Assert.That(PlaceLandscape.On("meadow", PlaceLandscape.Piece.Rocks), Is.True, "* turns a piece on everywhere");
            Assert.That(PlaceLandscape.For("pearlRiver"), Is.EqualTo(PlaceLandscape.Piece.All));
            Assert.That(PlaceLandscape.For("field"), Is.EqualTo(PlaceLandscape.Piece.Rocks));
            PlaceLandscape.Turn("pearlRiver", PlaceLandscape.Piece.Buildings, false);
            Assert.That(PlaceLandscape.On("pearlRiver", PlaceLandscape.Piece.Buildings), Is.False);
            Assert.That(PlaceLandscape.Make("meadow", PlaceFamilies.Field, 9, 7, Ground).Pieces, Is.EqualTo(PlaceLandscape.Piece.Relief | PlaceLandscape.Piece.Water | PlaceLandscape.Piece.Rocks));
        }

        [TestCase("meadow", PlaceFamilies.Field)]
        [TestCase("sengoku", PlaceFamilies.Mist)]
        [TestCase("carrhae", PlaceFamilies.Dust)]
        [TestCase("pearlRiver", PlaceFamilies.Field)]
        [TestCase("town", PlaceFamilies.Town)]
        public void TheReliefIsNothingOverTheLockedFloorAndItsQuietBand(string key, string family)
        {
            PlaceLandscape.Plan plan = Make(key, family);
            double qx = plan.Locked.HalfX + plan.Recipe.Quiet, qz = plan.Locked.HalfZ + plan.Recipe.Quiet;
            int checkedPoints = 0;
            for (double x = -qx; x <= qx; x += 0.5)
                for (double z = -qz; z <= qz; z += 0.5)
                {
                    if (Math.Max(Math.Max(0, Math.Abs(x) - plan.Locked.HalfX), Math.Max(0, Math.Abs(z) - plan.Locked.HalfZ)) > plan.Recipe.Quiet * 0.7) continue;
                    if (plan.Mounds.Any(m => Math.Abs(x - m.X) < m.Radius * m.Foot + 1 && Math.Abs(z - m.Z) < m.Radius * m.Foot + 1)) continue;
                    Assert.That(plan.Extra(x, z), Is.EqualTo(0.0), "at " + x + ", " + z);
                    checkedPoints++;
                }
            Assert.That(checkedPoints, Is.GreaterThan(1000));
        }

        [TestCase("meadow", PlaceFamilies.Field)]
        [TestCase("sengoku", PlaceFamilies.Mist)]
        public void TheReliefRisesSmoothlyFromTheFloorsEdge(string key, string family)
        {
            PlaceLandscape.Plan plan = Make(key, family, pieces: PlaceLandscape.Piece.Relief);
            // (out from each side of the floor, a metre at a time: no step steeper than 1.5 m in a metre, the steepest the families' hills give)
            foreach (var (dx, dz) in new[] { (1.0, 0.0), (-1.0, 0.0), (0.0, 1.0), (0.0, -1.0), (0.7, 0.7) })
            {
                double was = plan.Extra(dx * plan.Locked.HalfX, dz * plan.Locked.HalfZ);
                for (double d = 1; d < 300; d += 1)
                {
                    double x = dx * (plan.Locked.HalfX + d), z = dz * (plan.Locked.HalfZ + d), now = plan.Extra(x, z);
                    Assert.That(Math.Abs(now - was), Is.LessThan(1.5), key + " at " + x + ", " + z);
                    was = now;
                }
            }
        }

        [TestCase("meadow", PlaceFamilies.Field, 8)]
        [TestCase("agincourt", PlaceFamilies.Field, 8)]
        [TestCase("sengoku", PlaceFamilies.Mist, 15)]
        [TestCase("carrhae", PlaceFamilies.Dust, 4)]
        public void ACameraBehindTheGeneralSeesRollingLandNotAPlain(string key, string family, double least)
        {
            PlaceLandscape.Plan plan = Make(key, family, 30, 12, PlaceLandscape.Piece.Relief);
            // (the chase camera stands behind the general off the floor's near side (-z) and looks across it, to the far side (+z) and its ends: the land seen from 60 m to
            // 900 m out must climb and fall, not lie flat)
            foreach (double turn in new[] { 60.0, 90.0, 120.0 })
            {
                double a = turn * Math.PI / 180, low = double.MaxValue, high = double.MinValue;
                int turns = 0; double last = 0, slope = 0;
                for (double d = 60; d <= 900; d += 5)
                {
                    double h = plan.Extra(Math.Cos(a) * d, Math.Sin(a) * d);
                    low = Math.Min(low, h); high = Math.Max(high, h);
                    double s = h - last;
                    if (d > 60 && Math.Sign(s) != Math.Sign(slope) && Math.Abs(s) > 0.05) turns++;
                    if (Math.Abs(s) > 0.05) slope = s;
                    last = h;
                }
                Assert.That(high - low, Is.GreaterThan(least), key + " toward " + turn + " degrees: the land rises " + (high - low).ToString("0.0") + " m");
                Assert.That(turns, Is.GreaterThanOrEqualTo(2), key + " toward " + turn + " degrees: the land only rises or falls, it never rolls");
            }
        }

        // (the near grid's heights as the stage lays them with the landscape on: the shaped ground through PlaceRelief, the water and pads, the seam)
        private static double[] NearHeights(PlaceLandscape.Plan plan, out PlaceRelief.Grid grid)
        {
            grid = PlaceRelief.NearFor(plan.HalfX, plan.HalfZ, EnvLie.Margin);
            double[] h = PlaceRelief.Heights(plan.Shaped, plan.HalfX, plan.HalfZ, EnvLie.Margin, PlaceRelief.For(plan.Family, true));
            plan.Apply(h, grid);
            PlaceRelief.SeamEdge(h);
            return h;
        }

        [TestCase("meadow", PlaceFamilies.Field, 9, 7)]
        [TestCase("pearlRiver", PlaceFamilies.Field, 22, 11)]
        [TestCase("sengoku", PlaceFamilies.Mist, 11, 7)]
        [TestCase("carrhae", PlaceFamilies.Dust, 30, 20)]
        [TestCase("pyongyang", PlaceFamilies.Snow, 135, 9)]
        public void TheFloorIsStillTheSimsWithEveryPieceOn(string key, string family, double hx, double hz)
        {
            PlaceLandscape.Plan plan = Make(key, family, hx, hz);
            double[] h = NearHeights(plan, out PlaceRelief.Grid grid);
            PlaceFloorLock.Unit unit = PlaceFloorLock.ToUnit(h, grid.Samples);
            PlaceFloorLock.Quantise(unit);
            PlaceFloorLock.Check check = PlaceFloorLock.SameFloor(unit, PlaceFloorLock.Lattice.Of(grid), new PlaceFloorLock.Area(hx, hz, EnvLie.Margin), Sim);
            Assert.That(check.Same, Is.True, check.ToString());
        }

        [TestCase("meadow", PlaceFamilies.Field)]
        [TestCase("pearlRiver", PlaceFamilies.Field)]
        [TestCase("sengoku", PlaceFamilies.Mist)]
        public void NoWaterOrPadTouchesTheKeptRectangle(string key, string family)
        {
            PlaceLandscape.Plan plan = Make(key, family);
            PlaceRelief.Grid grid = PlaceRelief.NearFor(plan.HalfX, plan.HalfZ, EnvLie.Margin);
            int n = grid.Samples;
            double[] before = new double[n * n];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) before[j * n + i] = plan.Shaped(grid.X(i), grid.X(j));
            double[] after = (double[])before.Clone();
            plan.Apply(after, grid);
            int changed = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int k = j * n + i;
                    if (PlaceDress.Kept(grid.X(i), grid.X(j), plan.HalfX, plan.HalfZ)) Assert.That(after[k], Is.EqualTo(before[k]), "kept sample at " + grid.X(i) + ", " + grid.X(j));
                    else if (after[k] != before[k]) changed++;
                }
            Assert.That(changed, Is.GreaterThan(100), "the water and the pads change the land beyond the keep");
            foreach (PlaceWater.River r in plan.Rivers)
                for (int s = 0; s < r.X.Length; s++)
                    Assert.That(PlaceDress.Kept(r.X[s], r.Z[s], plan.HalfX, plan.HalfZ, r.Half + 12), Is.False, "the river's middle at " + r.X[s] + ", " + r.Z[s]);
        }

        // (live2: the meadow lays no river (PlaceDress.NoRiver); the field's battles are the Field family's river)
        [TestCase("field", PlaceFamilies.Field)]
        [TestCase("sengoku", PlaceFamilies.Mist)]
        [TestCase("edoMansion", PlaceFamilies.Snow)]   // (12-22: Pyongyang lays no river of the landscape's: the frozen Taedong is in its own ground)
        public void ARiverRunsOnlyDownhillUnderItsBanks(string key, string family)
        {
            PlaceLandscape.Plan plan = Make(key, family);
            Assert.That(plan.Rivers, Has.Count.EqualTo(1), key + " has a river");
            PlaceWater.River r = plan.Rivers[0];
            bool down = r.Level[0] >= r.Level[r.Level.Length - 1];
            for (int s = 1; s < r.Level.Length; s++)
            {
                Assert.That(down ? r.Level[s] <= r.Level[s - 1] : r.Level[s] >= r.Level[s - 1], Is.True, "the level climbs at point " + s);
                Assert.That(r.Level[s], Is.LessThanOrEqualTo(plan.Shaped(r.X[s], r.Z[s]) - PlaceWater.Freeboard + 1e-9), "the water stands over its land at point " + s);
            }
            Assert.That(PlaceWater.Surface(r).Triangles.Count, Is.EqualTo(6 * (r.X.Length - 1)));
        }

        [Test]
        public void CarvingOnlyLowersTheLandAndAPondsBanksHoldItsWater()
        {
            PlaceLandscape.Plan plan = Make("field", PlaceFamilies.Field, 9, 7);   // (live3: the meadow lays no pond of its own)
            Assert.That(plan.Ponds, Has.Count.EqualTo(1), "the field family's pond");
            PlaceRelief.Grid grid = PlaceRelief.NearFor(9, 7, EnvLie.Margin);
            int n = grid.Samples;
            var h = new double[n * n];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) h[j * n + i] = plan.Shaped(grid.X(i), grid.X(j));
            double[] was = (double[])h.Clone();
            Func<double, double, bool> skip = (x, z) => PlaceDress.Kept(x, z, 9, 7);
            foreach (PlaceWater.River r in plan.Rivers) PlaceWater.Carve(h, grid, r, skip);
            PlaceWater.Pond pond = plan.Ponds[0];
            PlaceWater.Carve(h, grid, pond, skip);
            for (int k = 0; k < h.Length; k++) Assert.That(h[k], Is.LessThanOrEqualTo(was[k]));
            // (the ground just past the rim stands over the water all round)
            for (int a = 0; a < 36; a++)
            {
                pond.Rim(a * Math.PI / 18, 1.5, out double x, out double z);
                int i = (int)Math.Round((x + grid.Half) / grid.Step), j = (int)Math.Round((z + grid.Half) / grid.Step);
                if (i < 0 || j < 0 || i >= n || j >= n) continue;
                Assert.That(h[j * n + i], Is.GreaterThan(pond.Level), "the bank at " + x + ", " + z);
            }
            // (and under the middle, the bowl's floor)
            int ci = (int)Math.Round((pond.X + grid.Half) / grid.Step), cj = (int)Math.Round((pond.Z + grid.Half) / grid.Step);
            Assert.That(h[cj * n + ci], Is.LessThan(pond.Level - 0.5));
        }

        [Test]
        public void CantonStandsTheWebsVillageRowFortsPaddiesAndPond()
        {
            const double hx = 22, hz = 11;
            PlaceLandscape.Plan plan = Make("pearlRiver", PlaceFamilies.Field, hx, hz);
            var houses = plan.Sites.Where(s => s.Style == "lingnan").ToList();
            var forts = plan.Sites.Where(s => s.Style == "fort").ToList();
            Assert.That(houses, Has.Count.EqualTo(10), "the web's six and four Lingnan houses");
            Assert.That(houses.All(s => s.X >= hx + 26 - 0.01 && s.X <= hx + 26 + 18.6), Is.True, "the row beyond the +x end, as the web's front = halfX + 26");
            Assert.That(houses.All(s => Math.Abs(s.Yaw + 90) < 3), Is.True, "their fronts face the field (-x)");
            Assert.That(forts, Has.Count.EqualTo(2));
            Assert.That(forts[0].X, Is.EqualTo(-34)); Assert.That(forts[0].Z, Is.EqualTo(hz + 92));
            Assert.That(forts[1].X, Is.EqualTo(58)); Assert.That(forts[1].Z, Is.EqualTo(hz + 118));
            // (the forts stand on their hills)
            Assert.That(plan.Extra(-34, hz + 92), Is.GreaterThan(15));
            Assert.That(plan.Paddies.Count, Is.GreaterThan(40));
            foreach (PlaceWater.Paddy p in plan.Paddies)
                Assert.That(Math.Abs(p.X) - p.HalfW >= hx + PlaceDress.Keep || Math.Abs(p.Z) - p.HalfD >= hz + PlaceDress.Keep, Is.True, "a paddy in the keep at " + p.X + ", " + p.Z);
            PlaceWater.Pond pond = plan.Ponds.Single(p => p.X == hx + 26 && p.Z == 48);
            Assert.That(pond.Level, Is.LessThan(plan.Shaped(pond.X + pond.Rx, pond.Z)), "the fengshui pond at the village's end, settled under its banks");
            Assert.That(plan.Rivers, Is.Empty, "Canton's water is the web's: its paddies and pond");
        }

        [Test]
        public void AHamletStandsOnLevelPadsOffTheFloorAndTheWater()
        {
            PlaceLandscape.Plan plan = Make("meadow", PlaceFamilies.Field, 9, 7);
            var houses = plan.Sites.Where(s => s.Style == "tudor").ToList();
            Assert.That(houses.Count, Is.GreaterThanOrEqualTo(4), "the field family's hamlets");
            foreach (PlaceLandscape.Site s in houses)
            {
                Assert.That(PlaceDress.Kept(s.X, s.Z, 9, 7, 20), Is.False);
                Assert.That(plan.Wet(s.X, s.Z, 4), Is.False);
            }
            // (next18: a grid a metre a sample over 1024 m, the hamlets 140 to 420 m out: on the page's own land's fall off the meadow's brow they stand past the near grid's 256)
            var grid = new PlaceRelief.Grid(1025, 1.0);
            int n = grid.Samples, levelled = 0;
            var h = new double[n * n];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) h[j * n + i] = plan.Shaped(grid.X(i), grid.X(j));
            plan.Apply(h, grid);
            foreach (PlaceLandscape.Pad p in plan.Pads)
            {
                int i = (int)Math.Round((p.X + grid.Half) / grid.Step), j = (int)Math.Round((p.Z + grid.Half) / grid.Step);
                if (i < 1 || j < 1 || i >= n - 1 || j >= n - 1) continue;
                Assert.That(h[j * n + i], Is.EqualTo(p.Level).Within(1e-6), "the pad's middle at " + p.X + ", " + p.Z);
                levelled++;
            }
            Assert.That(levelled, Is.GreaterThan(0));
        }

        [TestCase("meadow", PlaceFamilies.Field)]
        [TestCase("sengoku", PlaceFamilies.Mist)]
        [TestCase("pearlRiver", PlaceFamilies.Field)]
        public void TheTreesAndRocksKeepOffTheFloorTheWaterAndThePads(string key, string family)
        {
            PlaceLandscape.Plan plan = Make(key, family);
            var rules = new PlaceScatter.Rules();
            List<PlaceScatter.Thing> things = PlaceScatter.Plan(plan, plan.Shaped, rules);
            Assert.That(things.Count(t => PlaceScatter.IsTree(t.Kind)), Is.GreaterThan(500), "a landscape's trees");
            Assert.That(things.Count(t => !PlaceScatter.IsTree(t.Kind)), Is.GreaterThan(20), "and its rocks");
            foreach (PlaceScatter.Thing t in things)
            {
                Assert.That(PlaceDress.Kept(t.X, t.Z, plan.HalfX, plan.HalfZ, rules.From), Is.False, t.Kind + " at " + t.X + ", " + t.Z + " is in the keep");
                Assert.That(plan.OnPad(t.X, t.Z, 0), Is.False, t.Kind + " on a pad");
                if (PlaceScatter.IsTree(t.Kind)) Assert.That(plan.Wet(t.X, t.Z, 0), Is.False, t.Kind + " in the water");
            }
            Assert.That(things.Count(t => PlaceScatter.IsTree(t.Kind)), Is.LessThanOrEqualTo(rules.MaxTrees));
            // (the same plan, the same land)
            List<PlaceScatter.Thing> again = PlaceScatter.Plan(Make(key, family), plan.Shaped, rules);
            Assert.That(again.Count, Is.EqualTo(things.Count));
            for (int k = 0; k < things.Count; k += 97) { Assert.That(again[k].X, Is.EqualTo(things[k].X)); Assert.That(again[k].Kind, Is.EqualTo(things[k].Kind)); }
        }

        [Test]
        public void NoTreeStandsOnACliffAndTheSteepHasRocks()
        {
            PlaceLandscape.Plan plan = Make("meadow", PlaceFamilies.Field, 9, 7, PlaceLandscape.Piece.Trees | PlaceLandscape.Piece.Rocks);
            List<PlaceScatter.Thing> things = PlaceScatter.Plan(plan, (x, z) => 1.3 * x, new PlaceScatter.Rules { Reach = 400 });
            Assert.That(things.Count(t => PlaceScatter.IsTree(t.Kind)), Is.EqualTo(0));
            Assert.That(things.Count(t => !PlaceScatter.IsTree(t.Kind)), Is.GreaterThan(50));
        }

        [Test]
        public void TheCameraArmsTrunksComeFromTheTrees()
        {
            PlaceLandscape.Plan plan = Make("sengoku", PlaceFamilies.Mist, 11, 7);
            List<PlaceScatter.Thing> things = PlaceScatter.Plan(plan, plan.Shaped);
            List<double[]> posts = PlaceScatter.Posts(things, plan.Shaped, 200);
            var trunks = things.Where(t => PlaceScatter.IsTrunk(t.Kind) && t.X * t.X + t.Z * t.Z <= 200 * 200).ToList();
            Assert.That(posts, Has.Count.EqualTo(trunks.Count));
            Assert.That(posts.Count, Is.GreaterThan(10));
            // (the source's axes: x, then z turned over; the foot on the land, the top a tree's height above)
            Assert.That(posts[0][0], Is.EqualTo(trunks[0].X));
            Assert.That(posts[0][1], Is.EqualTo(-trunks[0].Z));
            Assert.That(posts[0][3], Is.EqualTo(plan.Shaped(trunks[0].X, trunks[0].Z)));
            Assert.That(posts[0][4] - posts[0][3], Is.EqualTo(trunks[0].Height));
        }

        [Test]
        public void TheWatersSurfacesFaceUp()
        {
            PlaceLandscape.Plan plan = Make("pearlRiver", PlaceFamilies.Field);
            foreach (PlaceWater.Mesh mesh in new[] { PlaceWater.Surface(plan.Paddies), PlaceWater.Surface(plan.Ponds[0]), PlaceWater.Surface(Make("field", PlaceFamilies.Field).Rivers[0]) })
            {
                Assert.That(mesh.Triangles.Count, Is.GreaterThan(0));
                for (int t = 0; t < mesh.Triangles.Count; t += 3)
                {
                    int a = mesh.Triangles[t], b = mesh.Triangles[t + 1], c = mesh.Triangles[t + 2];
                    double ax = mesh.Vertices[3 * a], az = mesh.Vertices[3 * a + 2];
                    double cross = (mesh.Vertices[3 * b] - ax) * (mesh.Vertices[3 * c + 2] - az) - (mesh.Vertices[3 * b + 2] - az) * (mesh.Vertices[3 * c] - ax);
                    Assert.That(cross, Is.LessThanOrEqualTo(1e-9), "triangle " + t / 3 + " winds counter-clockwise from above (faces down in Unity)");
                }
            }
        }

        [Test]
        public void AFamilysWoodsFollowThePlacesOwnPlanting()
        {
            // (next17: the plain's lone trees and clumps on open grassland, not the field's wall of woods: its woods share and trees a hectare from the page's)
            PlaceLandscape.Recipe field = PlaceLandscape.RecipeFor("field", PlaceFamilies.Field), plain = PlaceLandscape.RecipeFor("plain", PlaceFamilies.Field);
            Assert.That(plain.Woods, Is.EqualTo(field.Woods * 0.12 / 0.4).Within(1e-9));
            Assert.That(plain.WoodDensity, Is.LessThan(field.WoodDensity * 0.2));
            Assert.That(PlaceLandscape.WebDensity("plain", new[] { "broadleaf" }), Is.LessThan(PlaceLandscape.WebDensity("field", new[] { "broadleaf" })));
            // (never denser than the family the root was judged with: the meadow's wood stays)
            Assert.That(PlaceLandscape.RecipeFor("meadow", PlaceFamilies.Field).WoodDensity, Is.EqualTo(field.WoodDensity));
            // (a place the page plants no tree on stands none: Carrhae's shrubs its camelthorn)
            PlaceLandscape.Recipe carrhae = PlaceLandscape.RecipeFor("carrhae", PlaceFamilies.Dust);
            Assert.That(carrhae.Kinds.Take(4), Is.All.EqualTo(0));
            Assert.That(PlantTablesName(carrhae.ShrubSource), Is.EqualTo("thorn"));
            // (Canton's broadleaf its camphor, at a camphor's height)
            PlaceLandscape.Recipe canton = PlaceLandscape.RecipeFor("pearlRiver", PlaceFamilies.Field);
            Assert.That(PlantTablesName(canton.BroadSource), Is.EqualTo("camphor"));
            Assert.That(canton.BroadHeights, Is.Not.Null);
        }

        private static string PlantTablesName(int kind) => Hacs.Viewer.Env.Plants.PlantTables.KindNames[kind];
    }
}
