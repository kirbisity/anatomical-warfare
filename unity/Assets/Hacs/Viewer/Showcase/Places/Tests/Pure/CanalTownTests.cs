using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Prefs;
using Hacs.Viewer.Land;
using NUnit.Framework;
using Works = Hacs.Sim.Engine.Works;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>One Jiangnan town (12-22): the old water town's name leads to the canal town everywhere the viewer looks a place up, its two battle cards are drawn there under their own weather, and Qi Jiguang's trench is drawn as the sim has it.</summary>
    public sealed class CanalTownTests
    {
        private const double HalfX = 14, HalfZ = 9;   // (the two cards' own floor)

        [Test]
        public void TheOldWaterTownIsTheCanalTownAndNoOtherNameMoves()
        {
            foreach (string key in PlaceLevels.Keys) Assert.That(PlaceAlias.Of(key), Is.EqualTo(key == "jiangnan" ? "canaltown" : key));
            Assert.That(PlaceAlias.Of(null), Is.Null);
            Assert.That(PlaceLookResolver.Resolve("jiangnan").Key, Is.EqualTo("canaltown"));
            Assert.That(PlaceDress.Keys, Does.Contain("canaltown").And.Not.Contain("jiangnan"));
            Assert.That(PlaceTableData.Default().Rows.Keys, Does.Contain("canaltown").And.Not.Contain("jiangnan"));
            Assert.That(BattleSky.Offers("canaltown") && !BattleSky.Offers("jiangnan"));
        }

        [TestCase("wokou")]
        [TestCase("qiJiguang")]
        public void ItsTwoCardsAreDrawnThereUnderTheirOwnMist(string card)
        {
            ResolvedLook r = PlaceLookResolver.ResolveLevel(card);
            Assert.That(r.Key, Is.EqualTo("canaltown"));
            Assert.That(r.Data.Source, Is.EqualTo(PlaceSource.OpenAir));
            Assert.That(r.Data.WeatherName, Is.EqualTo("mist"));
            Assert.That(r.Brought);
            double[] fog = PlaceLevels.Level(card).Weather.Fog;
            Assert.That(r.Data.Visibility, Is.EqualTo(Hacs.Viewer.Env.EnvPlaces.Mist(fog[0], fog[1]).Visibility).Within(1e-9));
        }

        [Test]
        public void OnlyQiJiguangsFloorHasATrench()
        {
            (double near, double far) = PlaceTrench.Range("canaltown", HalfZ);
            Assert.That(PlaceTrench.Of("qiJiguang", near, far), Has.Count.EqualTo(1));
            Assert.That(PlaceTrench.Of("wokou", near, far), Is.Empty);
            Assert.That(PlaceTrench.Of(null, near, far), Is.Empty);
        }

        [Test]
        public void TheTrenchIsDrawnAsTheSimHasItAndNothingElseStandsOnTheFloor()
        {
            (double near, double far) = PlaceTrench.Range("canaltown", HalfZ);
            PlaceTrench trench = PlaceTrench.Of("qiJiguang", near, far).Single();
            Func<double, double, double> sim = EnvLie.Relief(new Works { Ditches = LevelDitches.Of["qiJiguang"] });
            var mesh = new TownMesh();
            trench.Lay(mesh);
            double deepest = 0, highest = 0;
            foreach (TownMesh.Part part in mesh.Parts.Values)
                foreach (P3 p in part.Positions)
                {
                    Assert.That(p.Z, Is.InRange(near - 1e-6, far + 1e-6), "between the houses and the quay");
                    if (Math.Abs(p.Z) > HalfZ || Math.Abs(p.X) > HalfX) continue;
                    Assert.That(p.Y, Is.EqualTo(sim(p.X, -p.Z)).Within(0.03), "the ground men stand on at " + p.X + ", " + p.Z);
                    deepest = Math.Min(deepest, p.Y); highest = Math.Max(highest, p.Y);
                }
            Assert.That(deepest, Is.LessThan(-0.55), "the ditch is there to see");
            Assert.That(highest, Is.GreaterThan(0.25), "and its bank");
            Assert.That(mesh.Vertices, Is.LessThan(8000));
        }

        [Test]
        public void TheTerrainLiesUnderTheTrenchAndIsWholePastIt()
        {
            (double near, double far) = PlaceTrench.Range("canaltown", HalfZ);
            PlaceTrench trench = PlaceTrench.Of("qiJiguang", near, far).Single();
            PlaceRelief.Grid grid = PlaceRelief.NearFor(HalfX, HalfZ, 2);
            int n = grid.Samples;
            var h = new double[n * n];
            Assert.That(trench.Lower(h, grid), Is.GreaterThan(15));
            double Ground(double x, double z)
            {
                double u = (x + grid.Half) / grid.Step, v = (z + grid.Half) / grid.Step;
                int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
                double a = u - i, b = v - j;
                return h[j * n + i] * (1 - a) * (1 - b) + h[j * n + i + 1] * a * (1 - b) + h[(j + 1) * n + i] * (1 - a) * b + h[(j + 1) * n + i + 1] * a * b;
            }
            var mesh = new TownMesh();
            trench.Lay(mesh);
            // (row by row of the mesh: the Terrain never over it on the fought floor, and level where the row ends)
            foreach (IGrouping<double, P3> row in mesh.Parts.Values.SelectMany(p => p.Positions).GroupBy(p => p.Z))
            {
                if (Math.Abs(row.Key) > HalfZ) continue;
                foreach (P3 p in row) Assert.That(Ground(p.X, p.Z), Is.LessThan(p.Y + 1e-6), "the paving shows through at " + p.X + ", " + p.Z);
                Assert.That(Ground(row.Min(p => p.X), row.Key), Is.EqualTo(0).Within(1e-9), "a hole past the trench's edge");
                Assert.That(Ground(row.Max(p => p.X), row.Key), Is.EqualTo(0).Within(1e-9), "a hole past the bank's edge");
            }
        }

        [Test]
        public void CerignolasDitchIsDrawnOnItsOwnSlopeAsTheSimHasIt()
        {
            (double near, double far) = PlaceTrench.Range("cerignola", 9);
            PlaceTrench trench = PlaceTrench.Of("cerignola", near, far).Single();
            // (a slope under it, as the place's land: the ditch is dug into the ground that is there)
            trench.Ground = (x, z) => 0.05 * x - 0.02 * z;
            Func<double, double, double> sim = EnvLie.Relief(new Works { Ditches = LevelDitches.Of["cerignola"] });
            var mesh = new TownMesh();
            trench.Lay(mesh);
            double deepest = 0;
            foreach (P3 p in mesh.Parts.Values.SelectMany(q => q.Positions).Where(q => Math.Abs(q.Z) <= 9))
            {
                Assert.That(p.Y, Is.EqualTo(trench.Ground(p.X, p.Z) + sim(p.X, -p.Z)).Within(0.03));
                deepest = Math.Min(deepest, p.Y - trench.Ground(p.X, p.Z));
            }
            Assert.That(deepest, Is.LessThan(-1.1), "the great ditch before the Spanish line");
        }

        [Test]
        public void TheCanalTownTakesTheHourAndTheWeather()
        {
            Assert.That(PlaceHours.Offers("canaltown"));
            foreach (string weather in WeatherPresets.Keys("canaltown"))
            {
                ResolvedLook day = PlaceLookResolver.ResolvePreset("canaltown", WeatherPresets.For("canaltown", weather));
                Assert.That(day.Data.Source, Is.EqualTo(PlaceSource.OpenAir), weather);
                Assert.That(PlaceWeatherLook.For("canaltown", day.Data.WeatherName, day.OwnWeather), Is.SameAs(PlaceWeatherLook.WetTown), weather);
                ResolvedLook night = PlaceLookResolver.ResolvePreset("canaltown", PlaceHours.Compose("canaltown", "night", weather));
                Assert.That(night.Data.Night && night.Data.Wet == day.Data.Wet && night.Data.FallKind == day.Data.FallKind, weather);
            }
        }
    }
}
