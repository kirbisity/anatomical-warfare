using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Prefs;
using Hacs.Viewer.Land;
using NUnit.Framework;
using Works = Hacs.Sim.Engine.Works;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>One Jiangnan town (12-22): the old water town's name leads to the canal town everywhere the viewer looks a place up, its two battle cards are drawn there under their own weather, and only Qi Jiguang's stands low earth on its square.</summary>
    public sealed class CanalTownTests
    {
        private const double HalfX = 14, HalfZ = 9;   // (the two cards' own floor)

        [Test]
        public void TheBoardsCarryRealWritingReadFromTheRight()
        {
            // (every name can be written, and no two that follow one another in a row are the same: the plan's shops take every fifth board)
            Assert.That(TownSigns.Shops.Length, Is.GreaterThanOrEqualTo(12));
            foreach (string name in TownSigns.Shops.Concat(TownSigns.Arches)) foreach (char c in name) Assert.That(TownSigns.Has(c), name);
            for (int k = 0; k < 40; k++) Assert.That(TownSigns.Shops[k * 5 % TownSigns.Shops.Length], Is.Not.EqualTo(TownSigns.Shops[(k + 1) * 5 % TownSigns.Shops.Length]));
            // (from the right: on a face that looks along +z the reader's right is the frame's -x, so the first character lies at the lower x)
            double Middle(string text, int looks)
            {
                var mesh = new TownMesh();
                TownSigns.Row(mesh, new TownFrame(new P3(0, 0, 0), 0), text, 0, 1, 0, 0.3, 0.4, looks, "gilt");
                TownMesh.Part part = mesh.Parts["gilt"];
                Assert.That(part.Indices.Count, Is.GreaterThan(60));
                foreach (P3 n in part.Normals) Assert.That(n.Z * looks, Is.GreaterThan(0.99));
                return part.Positions.Average(p => p.X);
            }
            Assert.That(Middle("\u8336 ", 1), Is.LessThan(-0.15));
            Assert.That(Middle(" \u8336", 1), Is.GreaterThan(0.15));
            Assert.That(Middle("\u8336 ", -1), Is.GreaterThan(0.15));
            // (and the town wears them: the shops' boards and the two arches are gilt writing, far more than the strokes they had)
            int gilt = CanalTown.For("canaltown").Build(new TownPlan.Settings { Full = 400, Middle = 400 }).Sum(b => b.Mesh.Parts.TryGetValue("gilt", out TownMesh.Part part) ? part.Indices.Count / 3 : 0);
            Assert.That(gilt, Is.InRange(2000, 60000));
        }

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
            // (round 4: the raiders come up the canals in the morning mist: the cards take the town's low sun through it)
            Assert.That(PlaceWeatherLook.For(r.Key, r.Data.WeatherName, r.OwnWeather), Is.SameAs(PlaceWeatherLook.CanalDawn));
            double[] fog = PlaceLevels.Level(card).Weather.Fog;
            // (final: the card's mist seen further at this town (PlaceLookResolver.MistReach): at the page's own the far bank was lost)
            Assert.That(PlaceLookResolver.MistReach["canaltown"], Is.GreaterThan(1));
            Assert.That(r.Data.Visibility, Is.EqualTo(Hacs.Viewer.Env.EnvPlaces.Mist(fog[0], fog[1]).Visibility * PlaceLookResolver.MistReach["canaltown"]).Within(1e-9));
        }

        [Test]
        public void NoCardDigsUpTheSquareAndOnlyQiJiguangsStandsEarthOnIt()
        {
            (double near, double far) = PlaceTrench.Range(HalfZ);
            foreach (string card in new[] { "wokou", "qiJiguang", null }) Assert.That(PlaceTrench.Of(card, near, far), Is.Empty, card);
            Assert.That(LevelWorks.For("qiJiguang").Works.Ditches, Is.Null);
            Assert.That(PlaceWorks.Draws("wokou"), Is.False);
            PlaceWorks.Laid laid = PlaceWorks.Lay("qiJiguang", HalfX, HalfZ, (x, z) => 0);
            Assert.That(laid.Low.Parts.Keys, Does.Contain("rammedearth"));
            Assert.That(laid.Tall.Vertices + laid.Water.Vertices, Is.EqualTo(0), "low enough never to be hidden from the view");
            Assert.That(laid.Vertices, Is.InRange(500, 12600));
        }

        [Test]
        public void CerignolasDitchIsDrawnOnItsOwnSlopeAsTheSimHasIt()
        {
            (double near, double far) = PlaceTrench.Range(9);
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

        private static IEnumerable<P3> Points(IEnumerable<TownPlan.Block> blocks, string but) => blocks.SelectMany(b => b.Mesh.Parts).Where(q => q.Key != but).SelectMany(q => q.Value.Positions);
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
                // (round 5: the far-row house across the square's bridge's lane is drawn the narrower by the lane, the simulation's wall as it is: nobody reaches the far bank)
                double lane = CanalTown.AcrossTheLane(x, z, w) ? CanalTown.LaneEast - (x - w / 2) : 0;
                Assert.That(drawn.Max(p => p.X) - drawn.Min(p => p.X), Is.InRange(w - lane - 0.1, w - lane + 3), "house " + item.First);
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
            Assert.That(vertices, Is.InRange(150000, 470000));   // (round 4: 450 000 before the square's life and each house's own staining; its battles stood at 7.8 ms of 16.7)
            Assert.That(built.Count, Is.LessThan(150));
            foreach (P3 p in Points(built))
            {
                Assert.That(!double.IsNaN(p.X + p.Y + p.Z));
                // (over 3 m the square's old tree, at its west end, may reach its boughs)
                // (round 4: what lies flat on the flags, the rain in their hollows and the gutters' slots, stops nobody)
                if (p.Y >= 0 && p.Y < 0.05) continue;
                Assert.That(p.Y > 3 || Math.Abs(p.X) >= CanalTown.CourtX || Math.Abs(p.Z) >= CanalTown.CourtZ, "on the court at " + p.X + ", " + p.Y + ", " + p.Z);
            }
            foreach (P3 n in built.SelectMany(b => b.Mesh.Parts.Values).SelectMany(q => q.Normals)) if (!(Math.Abs(n.Length - 1) < 1e-6)) Assert.Fail("a normal of length " + n.Length);
        }

        [Test]
        public void TheSquaresBridgeCrossesFromAnOpenRailAndItsPoolsLieWithinTheirSlabs()
        {
            List<TownPlan.Block> built = CanalTown.For("canaltown").Build();
            // (the bridge's crown over the middle of the canal; no rail post or bar across its steps)
            double mid = -(CanalTown.Bank + CanalTown.FarBank) / 2;
            Assert.That(Points(built).Count(p => Math.Abs(p.X - CanalTown.SquareBridge) < 1.5 && Math.Abs(p.Z - mid) < 1 && p.Y > 1.7 && p.Y < 3), Is.GreaterThan(8), "the bridge's crown");
            // (not the willows' leaves, which hang over the rail's line)
            Assert.That(Points(built.Select(b => b).ToList(), "willowleaf").Count(p => Math.Abs(p.X - CanalTown.SquareBridge) < 1.2 && Math.Abs(p.Z + CanalTown.Bank - 0.25) < 0.1 && p.Y > 0.5 && p.Y < 0.8), Is.EqualTo(0), "the rail stands across the bridge's foot");
            Assert.That(Points(built).Count(p => Math.Abs(p.X - 12) < 1.2 && Math.Abs(p.Z + CanalTown.Bank - 0.25) < 0.1 && p.Y > 0.3), Is.GreaterThan(0), "the rail beside it");
            // (each pool within one slab of the paving's plan, held by its joints)
            List<TownMesh.Part> pools = built.SelectMany(b => b.Mesh.Parts).Where(q => q.Key == "flagpool").Select(q => q.Value).ToList();
            Assert.That(pools.Sum(q => q.Positions.Count), Is.GreaterThan(100));
            foreach (TownMesh.Part pool in pools)
                for (int k = 0; k + 2 < pool.Positions.Count; k += 3)
                {
                    P3 middle = pool.Positions[k];
                    GiwaKit.FlagAt(middle.X, middle.Z, out double x0, out double x1, out double z0, out double z1);
                    Assert.That(x1 - x0, Is.InRange(0.55, 1.75));
                    for (int e = 1; e < 3; e++)
                    {
                        P3 p = pool.Positions[k + e];
                        Assert.That(p.X > x0 && p.X < x1 && p.Z > z0 && p.Z < z1, "a pool's rim over a joint at " + p.X + ", " + p.Z);
                    }
                }
            // (the paving's plan repeats: a slab's sides one tile on are the same slab's)
            int id = GiwaKit.FlagAt(3.3, -2.1, out double a0, out double a1, out double b0, out double b1);
            Assert.That(GiwaKit.FlagAt(3.3 + GiwaKit.FlagTile, -2.1 - GiwaKit.FlagTile, out double c0, out double c1, out double d0, out double d1), Is.EqualTo(id));
            Assert.That(c0 - a0, Is.EqualTo(GiwaKit.FlagTile).Within(1e-9));
            Assert.That(d1 - b1, Is.EqualTo(-GiwaKit.FlagTile).Within(1e-9));
        }

        [Test]
        public void TheMarketStandsInTheSquareButNotBesideQiJiguangsArmy()
        {
            string was = PlaceVariants.Level;
            try
            {
                int Cloth() { List<TownPlan.Block> built = CanalTown.For("canaltown").Build(); return built.Sum(b => b.Mesh.Parts.Where(q => q.Key == "fadedred" || q.Key == "greens").Sum(q => q.Value.Normals.Count)); }
                foreach (string level in new[] { null, "wokou" }) { PlaceVariants.Level = level; Assert.That(Cloth(), Is.GreaterThan(0), level ?? "the ground"); }
                PlaceVariants.Level = "qiJiguang";
                Assert.That(Cloth(), Is.EqualTo(0), "no awnings, no greens");
                Assert.That(PlaceVariants.Has("canaltown", "qiJiguang", "town"));
            }
            finally { PlaceVariants.Level = was; }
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
            Assert.That(CanalTown.Paved(0, 0) > 0.6 && CanalTown.Paved(5.75, 8.5) > 0.97 && CanalTown.Paved(0, 300) == 0);   // (round 5: off the walked lines a film of dirt lies on the flags)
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
            Assert.That(PlaceWeatherLook.For("canaltown", "mist", false), Is.SameAs(PlaceWeatherLook.CanalDawn), "the two cards' mist is the town's own day too");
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
                Assert.That(PlaceWeatherLook.For("canaltown", day.Data.WeatherName, day.OwnWeather), Is.SameAs(day.Data.WeatherName == "canalmist" ? PlaceWeatherLook.CanalDawn : PlaceWeatherLook.WetTown), weather);   // (round 4: its own day the low sun through the mist; the overcast under its showers and its cloud)
                ResolvedLook night = PlaceLookResolver.ResolvePreset("canaltown", PlaceHours.Compose("canaltown", "night", weather));
                Assert.That(night.Data.Night && night.Data.Wet == day.Data.Wet && night.Data.FallKind == day.Data.FallKind, weather);
            }
        }
    }
}
