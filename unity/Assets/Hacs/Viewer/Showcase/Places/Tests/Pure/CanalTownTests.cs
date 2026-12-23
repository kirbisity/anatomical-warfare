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
            // (final: the card's mist seen further at this town (PlaceLookResolver.MistReach): at the page's own the far bank was lost)
            Assert.That(PlaceLookResolver.MistReach["canaltown"], Is.GreaterThan(1));
            Assert.That(r.Data.Visibility, Is.EqualTo(Hacs.Viewer.Env.EnvPlaces.Mist(fog[0], fog[1]).Visibility * PlaceLookResolver.MistReach["canaltown"]).Within(1e-9));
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
            Func<double, double, double> sim = EnvLie.Relief(new Works { Ditches = LevelWorks.For("qiJiguang").Works.Ditches });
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
            Func<double, double, double> sim = EnvLie.Relief(new Works { Ditches = LevelWorks.For("cerignola").Works.Ditches });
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

        private static IEnumerable<P3> Points(IEnumerable<TownPlan.Block> blocks) => blocks.SelectMany(b => b.Mesh.Parts.Values).SelectMany(q => q.Positions);

        [Test]
        public void EverySolidOfThePlanIsNamedOnceAndDrawnWhereItStands()
        {
            CanalTown town = CanalTown.For("canaltown");
            var named = new int[town.Solids.Count];
            foreach (TownPlan.Item item in town.Items)
            {
                for (int k = 0; k < item.Count; k++) named[item.First + k]++;
                if (CanalTown.Unseen(item.Kind)) continue;
                P3[] drawn = Points(town.Build(null, item)).ToArray();
                if (item.Count == 0) { Assert.That(drawn, Is.Not.Empty, item.Kind); continue; }
                if (item.Kind == "jars" && drawn.Length == 0) continue;   // (jars on the skyline are not drawn)
                TownSolid s = town.Solids[item.First], e = town.Solids[item.First + item.Count - 1];
                if (item.Kind == "quayrail" && drawn.Length == 0) { Assert.That(town.Out(s.At[0], -s.At[1]) + s.Size[0] > 45 || s.Size[0] < 0.75, "a rail near the fight is drawn"); continue; }
                double x = (s.At[0] + e.At[0]) / 2, z = -(s.At[1] + e.At[1]) / 2;
                Assert.That(drawn.Min(p => p.X) - 0.1 < x && drawn.Max(p => p.X) + 0.1 > x && drawn.Min(p => p.Z) - 0.1 < z && drawn.Max(p => p.Z) + 0.1 > z, item.Kind + " " + item.First + " stands elsewhere");
                Assert.That(drawn.Min(p => p.Y), Is.LessThan(0.35), item.Kind + " " + item.First + " floats");
                if (item.Kind != "house") continue;
                // (its walls are the solid's: nothing but the eaves, the pent roof, the lanterns and the gallery past them)
                double turned = Math.Abs(Math.Sin(s.Yaw.Value)), w = s.Size[0] * (1 - turned) + s.Size[1] * turned, d = s.Size[1] * (1 - turned) + s.Size[0] * turned;
                Assert.That(drawn.Max(p => p.X) - drawn.Min(p => p.X), Is.InRange(w - 0.1, w + 3), "house " + item.First);
                Assert.That(drawn.Max(p => p.Z) - drawn.Min(p => p.Z), Is.InRange(d - 0.1, d + 3), "house " + item.First);
            }
            Assert.That(named, Is.All.EqualTo(1));
        }

        [Test]
        public void TheTownIsWithinItsVerticesAndItsCourtIsClear()
        {
            List<TownPlan.Block> built = CanalTown.For("canaltown").Build();
            int vertices = built.Sum(b => b.Mesh.Vertices);
            TestContext.WriteLine(built.Count + " blocks, " + built.Sum(b => b.Mesh.Parts.Count) + " renderers (" + built.Where(b => b.Cast).Sum(b => b.Mesh.Parts.Count) + " casting), " + vertices + " vertices, " + built.Sum(b => b.Mesh.Triangles) + " triangles");
            Assert.That(vertices, Is.InRange(150000, 450000));
            Assert.That(built.Count, Is.LessThan(150));
            foreach (P3 p in Points(built))
            {
                Assert.That(!double.IsNaN(p.X + p.Y + p.Z));
                // (over 3 m the square's old tree, at its west end, may reach its boughs)
                Assert.That(p.Y > 3 || Math.Abs(p.X) >= CanalTown.CourtX || Math.Abs(p.Z) >= CanalTown.CourtZ, "on the court at " + p.X + ", " + p.Y + ", " + p.Z);
            }
            foreach (P3 n in built.SelectMany(b => b.Mesh.Parts.Values).SelectMany(q => q.Normals)) if (!(Math.Abs(n.Length - 1) < 1e-6)) Assert.Fail("a normal of length " + n.Length);
        }

        [Test]
        public void ItsGroundIsLevelButForTheCanalWhichIsUnderWaterAtTheQuays()
        {
            CanalTown town = CanalTown.For("canaltown");
            for (double x = -40; x <= 40; x += 1)
                for (double z = -11; z <= 40; z += 1) Assert.That(town.GroundAt(x, z), Is.EqualTo(0));
            foreach (double z in new[] { -CanalTown.Bank, -15, -CanalTown.FarBank }) Assert.That(town.GroundAt(0, z), Is.LessThan(CanalTown.Water - 0.2), "the water meets the quay's face at " + z);
            Assert.That(town.GroundAt(0, -19), Is.EqualTo(0), "the far bank");
            Assert.That(CanalTown.Held(0, 0) == 1 && CanalTown.Held(200, -15) == 1 && CanalTown.Held(0, 200) == 0);
            Assert.That(CanalTown.Paved(0, 0) == 1 && CanalTown.Paved(0, 300) == 0);
        }

        /// <summary>The share (%) of the picture that is the canal's water, seen over the quay's kerb and low panels.</summary>
        private static double WaterSeen((P3 Eye, P3 Aim) view, double fov, double aspect = 16.0 / 9)
        {
            P3 f = (view.Aim - view.Eye).Unit, r = P3.Cross(P3.Up, f).Unit, u = P3.Cross(f, r);
            double t = Math.Tan(fov * Math.PI / 360);
            int seen = 0;
            for (int i = 0; i < 160; i++)
                for (int j = 0; j < 90; j++)
                {
                    P3 d = f + r * (((i + 0.5) / 80 - 1) * t * aspect) + u * (((j + 0.5) / 45 - 1) * t);
                    if (d.Y >= 0 || d.Z >= 0) continue;
                    double z = view.Eye.Z + d.Z * (CanalTown.Water - view.Eye.Y) / d.Y;
                    if (z < -CanalTown.Bank && z > -CanalTown.FarBank && view.Eye.Y + d.Y * (-CanalTown.Bank - view.Eye.Z) / d.Z > 0.4) seen++;
                }
            return 100.0 * seen / (160 * 90);
        }

        [Test]
        public void ItsLanternsStandRoundTheCourtAndItsNightIsItsOwn()
        {
            List<double[]> lamps = CanalTown.For("canaltown").Lamps();
            Assert.That(lamps.Count, Is.EqualTo(4), "the four real lamps a phone can pay for");
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) Assert.That(lamps.Count(l => l[0] * x > 2 && l[2] * z > 5), Is.EqualTo(1), "a lamp at each quarter of the court");
            foreach (double[] l in lamps) Assert.That(Math.Abs(l[0]) < 20 && Math.Abs(l[2]) < 12 && l[1] > 1.5 && l[1] < 4, "at " + l[0] + ", " + l[1] + ", " + l[2]);
            Assert.That(PlaceWeatherLook.For("canaltown", "canalmist", true, false, true), Is.SameAs(PlaceWeatherLook.TownNight));
            Assert.That(PlaceWeatherLook.For("edoMansion", "x", true, false, true), Is.SameAs(PlaceWeatherLook.BlueHour));
            Assert.That(PlaceWeatherLook.TownNight.Lamps, Is.GreaterThan(PlaceWeatherLook.BlueHour.Lamps));
            Assert.That(PlaceWeatherLook.For("canaltown", "mist", false), Is.SameAs(PlaceWeatherLook.WetTown), "the two cards' mist is the town's too");
        }

        [Test]
        public void ItsMistLetsTheHousesAtSixtyMetresBeSeen()
        {
            foreach (string card in new[] { "wokou", "qiJiguang" })
            {
                double thin = Hacs.Viewer.Env.EnvConfig.Air.Koschmieder / PlaceLookResolver.ResolveLevel(card).Data.Visibility * PlaceDress.For("canaltown").HazeGain;
                Assert.That(Math.Exp(-thin * 60), Is.GreaterThan(0.6), card);
            }
        }

        [Test]
        public void TheTownStandsAmongItsFields()
        {
            CanalTown town = CanalTown.For("canaltown");
            PlaceLandscape.Plan plan = PlaceLandscape.Make("canaltown", PlaceFamilies.Town, 18, 9, town.GroundAt, PlaceLandscape.Piece.All, true);
            TestContext.WriteLine(plan.Paddies.Count + " paddies, " + plan.Sites.Count + " houses, " + plan.Planted.Count + " planted");
            Assert.That(plan.Paddies.Count, Is.InRange(30, 200));
            Assert.That(plan.Sites.Count, Is.GreaterThan(25));
            foreach (PlaceWater.Paddy p in plan.Paddies)
            {
                Assert.That(p.Rice, Is.False);
                for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) Assert.That(town.GroundAt(p.X + i * p.HalfW, p.Z + j * p.HalfD), Is.EqualTo(0), "a paddy in a canal at " + p.X + ", " + p.Z);
                Assert.That(Math.Abs(p.X) - p.HalfW > 118 || p.Z - p.HalfD > 60 || p.Z + p.HalfD < -60, "a paddy in the town");
            }
            foreach (PlaceScatter.Thing t in plan.Planted) Assert.That(town.GroundAt(t.X, t.Z), Is.EqualTo(0), "a tree in the water");
            Assert.That(town.GroundAt(129, 100), Is.LessThan(CanalTown.Water - 0.2), "a side canal runs out through them");
        }

        [Test]
        public void TheOpeningCamerasSeeTheWater()
        {
            foreach (int way in new[] { -1, 1 })
                foreach (double z in new[] { -4.0, 0, 3 })
                    Assert.That(WaterSeen(WaterView.Opening("canaltown", new P3(-10 * way, 1, z), way, 0), 40), Is.GreaterThan(3), "behind the general at z " + z);
            foreach (double z in new[] { -3.0, 0, 3 }) Assert.That(WaterSeen(WaterView.Wide("canaltown", new P3(0, 1, z), 10), WaterView.WideFov), Is.GreaterThan(3), "the custom ground's wide");
            Assert.That(WaterView.Share(0) == 1 && WaterView.Share(WaterView.Hold) == 1 && WaterView.Share(WaterView.Hold + WaterView.Ease) == 0);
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
