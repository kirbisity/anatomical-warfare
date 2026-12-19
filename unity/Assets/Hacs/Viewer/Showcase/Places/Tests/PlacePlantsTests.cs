using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Viewer.Env;
using Hacs.Viewer.Env.Plants;
using Hacs.Viewer.Land;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // The plants of a staged place (PlacePlants, slice L0 session 3): what stands is what the source plants there (each tree, shrub and tuft of Planting where it put
    // it, as tall, in the form its kind's own numbers give), on the fought floor only what the source lets lie underfoot; and the ground's grass is the land's blades over its sward, straw where the land
    // is dry, so two places with other numbers have other plants.
    public sealed class PlacePlantsTests
    {
        private const double HalfX = 20, HalfZ = 12;
        private static readonly ForestLook Wood = new ForestLook();

        private static (HeightField height, double keepX, double keepZ) HeightOf(LandPlace land)
        {
            LieArena arena = LieArena.Of(HalfX, HalfZ);
            double keepX = Math.Max(double.IsNaN(land.KeepX) ? 0 : land.KeepX, arena.HalfX + 2), keepZ = Math.Max(double.IsNaN(land.KeepZ) ? 0 : land.KeepZ, arena.HalfZ + 2);
            return (new HeightField(land, keepX, keepZ, EnvLie.Of(land, arena)), keepX, keepZ);
        }

        private static double[] SunOf(string key)
        {
            PlantPlace place = PlantTables.Place(key);
            return EnvAir.SunWay(place.SunAzimuth, place.SunElevation);
        }

        private static TreeKind Kind(string name) => PlantTables.Kinds[Array.IndexOf(PlantTables.KindNames, name)];

        [Test]
        public void AKindIsStoodByItsOwnNumbers()
        {
            double tallFrom = Wood.TallFrom;
            Assert.That(PlacePlants.FormOf(Kind("pine"), tallFrom + 4, tallFrom), Is.EqualTo(PlacePlants.Form.Tree), "a pine as tall as the wood's tall ones");
            Assert.That(PlacePlants.FormOf(Kind("broadleaf"), tallFrom + 1, tallFrom), Is.EqualTo(PlacePlants.Form.Tree), "a broadleaf as tall");
            Assert.That(PlacePlants.FormOf(Kind("pine"), tallFrom - 2, tallFrom), Is.EqualTo(PlacePlants.Form.Young), "a pine lower than them");
            Assert.That(PlacePlants.FormOf(Kind("olive"), 5, tallFrom), Is.EqualTo(PlacePlants.Form.Young), "an olive (4 to 7 m)");
            Assert.That(PlacePlants.FormOf(Kind("shrub"), 2, tallFrom), Is.EqualTo(PlacePlants.Form.Shrub), "a shrub (1.3 to 3.4 m)");
            Assert.That(PlacePlants.FormOf(Kind("bracken"), 1, tallFrom), Is.EqualTo(PlacePlants.Form.Fern), "bracken (0.7 to 1.5 m)");
            Assert.That(PlacePlants.FormOf(Kind("dock"), 0.8, tallFrom), Is.EqualTo(PlacePlants.Form.Fern), "dock (0.6 to 1.2 m)");
            foreach (string low in new[] { "bunch", "thorn", "rosette" })
                Assert.That(PlacePlants.FormOf(Kind(low), 0.3, tallFrom), Is.EqualTo(PlacePlants.Form.Tuft), low + ": a tuft of the ground's, no taller than 0.6 m");
        }

        [Test]
        public void EachPlaceStandsWhatItsSourcePlantsWhereItPlantsItAndOnTheFloorOnlyWhatLiesUnderfoot()
        {
            var mixes = new Dictionary<string, string>();
            foreach (string key in new[] { "carrhae", "mobei", "plain", "catalaunian", "cerignola", "agincourt", "pearlRiver", "lastgate", "meadow" })
            {
                LandPlace land = LandPlaces.Find(key);
                (HeightField height, double keepX, double keepZ) = HeightOf(land);
                List<PlacePlants.Stand> stands = PlacePlants.Plan(key, height, SunOf(key), HalfX, HalfZ, Wood.TreeReach, Wood.TallFrom);
                List<PlantedTree> planted = Planting.PlantTrees(PlantTables.Place(key), height, SunOf(key), keepX, keepZ, new List<Footprint>())
                    .Where(t => Math.Abs(t.X) <= Wood.TreeReach && Math.Abs(t.Z) <= Wood.TreeReach).ToList();
                List<PlacePlants.Stand> grown = stands.Where(s => s.Form != PlacePlants.Form.Rock).ToList();
                // (after them the floor's natural edges, NaturalEdges: the owner, 2026-12-18, no fences round a battlefield)
                var edgeTrees = new List<PlantedTree>();
                NaturalEdges.Plant(key, HalfX, HalfZ, height, SunOf(key), edgeTrees, new List<PlantedRock>());
                int edges = edgeTrees.Count(t => Math.Abs(t.X) <= Wood.TreeReach && Math.Abs(t.Z) <= Wood.TreeReach);
                Assert.That(grown.Count, Is.EqualTo(planted.Count + edges), key + ": every tree, shrub and tuft the source plants within the wood's reach is stood, then the edges'");
                for (int i = 0; i < planted.Count; i++)
                {
                    Assert.That(grown[i].X, Is.EqualTo(planted[i].X), key + ": where the source put it");
                    Assert.That(grown[i].Z, Is.EqualTo(planted[i].Z), key + ": where the source put it");
                    Assert.That(grown[i].Height, Is.EqualTo(planted[i].Height), key + ": as tall");
                    Assert.That(grown[i].Kind, Is.EqualTo(planted[i].Kind), key + ": of its kind");
                }
                // (on the fought floor only what the source lets lie underfoot: a kind no taller than TreesUnderfoot, a stone no bigger than RocksUnderfoot)
                foreach (PlacePlants.Stand s in stands)
                {
                    if (Math.Abs(s.X) > HalfX || Math.Abs(s.Z) > HalfZ) continue;
                    if (s.Form == PlacePlants.Form.Rock)
                        Assert.That(s.Height, Is.LessThanOrEqualTo(PlantTables.RocksUnderfoot), key + ": a rock of " + s.Height + " m on the fought floor at " + s.X + ", " + s.Z);
                    else
                        Assert.That(PlantTables.Kinds[s.Kind].HeightHi, Is.LessThanOrEqualTo(PlantTables.TreesUnderfoot), key + ": a " + PlantTables.KindNames[s.Kind] + " on the fought floor at " + s.X + ", " + s.Z);
                }
                mixes[key] = string.Join(" ", stands.GroupBy(s => s.Form + "/" + s.Kind).OrderBy(g => g.Key).Select(g => g.Key + ":" + g.Count()));
            }
            Assert.That(mixes.Values.Sum(m => m.Length), Is.GreaterThan(0), "no place stands anything");
            foreach ((string a, string b) in new[] { ("mobei", "carrhae"), ("lastgate", "plain"), ("cerignola", "pearlRiver"), ("agincourt", "catalaunian") })
                Assert.That(mixes[a], Is.Not.EqualTo(mixes[b]), a + " and " + b + " have other numbers, so other plants: " + mixes[a] + " | " + mixes[b]);
        }

        [Test]
        public void TheGrassIsTheLandsBladesOverItsSwardAndStrawWhereTheLandIsDry()
        {
            var straw = new Dictionary<string, double>();
            foreach (LandPlace land in LandPlaces.All.Where(p => PlacePlants.PlantedOf(p.Name) != null))
            {
                (HeightField height, _, _) = HeightOf(land);
                NearMapData map = NearMapBuilder.Build(land, height, SunOf(land.Name), new NearShadow[0], new NearFootprint[0]);
                List<PlacePlants.Stand> grass = PlacePlants.Grass(land, map, 3000, Wood.GrassReach, 7);
                Assert.That(grass.Count, Is.GreaterThan(0), land.Name + ": no grass");
                foreach (PlacePlants.Stand s in grass)
                {
                    double sward = PlaceGround.MapAt(map, s.X, s.Z, 1);
                    Assert.That(s.Form == PlacePlants.Form.Grass || s.Form == PlacePlants.Form.Dry, Is.True);
                    Assert.That(s.Height, Is.GreaterThanOrEqualTo(PlacePlants.LeastBlade), land.Name + ": a blade the source would not draw");
                    Assert.That(s.Height, Is.InRange(land.BladeLow * sward - 1e-9, land.BladeHigh * sward + 1e-9), land.Name + ": a tuft as tall as the land's blade over its sward (" + sward + ")");
                }
                Assert.That(Math.Sqrt(grass.Max(s => s.X * s.X + s.Z * s.Z)), Is.LessThanOrEqualTo(Wood.GrassReach + 1e-9), land.Name + ": sown within the wood's reach");
                straw[land.Name] = grass.Count(s => s.Form == PlacePlants.Form.Dry) / (double)grass.Count;
            }
            // (the drier the land's numbers, the more of its grass is straw: the land with the most DryShare against the one with the least)
            LandPlace wettest = LandPlaces.All.Where(p => straw.ContainsKey(p.Name)).OrderBy(p => p.DryShare).First();
            LandPlace driest = LandPlaces.All.Where(p => straw.ContainsKey(p.Name)).OrderBy(p => p.DryShare).Last();
            Assert.That(driest.DryShare, Is.GreaterThan(wettest.DryShare));
            Assert.That(straw[driest.Name], Is.GreaterThan(straw[wettest.Name]), driest.Name + " (dry share " + driest.DryShare + ") against " + wettest.Name + " (" + wettest.DryShare + ")");
        }
    }
}
